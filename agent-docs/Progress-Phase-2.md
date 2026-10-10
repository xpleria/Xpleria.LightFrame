# Progress — Phase 2: Hosting spine, load moment, ownership

> Status: **P2 complete and gated. P3 (module lifecycle & DI discovery) complete — see
> Progress-Phase-3.md.**

Source plan: `agent-docs/Phase-Plan.md` §Phase 2, `docs/upgrade/05-Hosting.md` (§5.2/5.2.1/5.3),
`docs/upgrade/01-Core-Abstractions.md` (§1.2.1 four moments, §1.2.2 `ILoadableElement`),
`docs/upgrade/10-Migration-Guide.md` §"Phase 1 — Host on the generic host".

## What lands (forward contracts per the anti-overhaul table)

| Contract | Where |
|---|---|
| `ILoadableElement` with default interface members | `Xpleria.LightFrame.Abstractions` |
| Single-flight `LoadAsync` on `BaseModule<TComponent,TPlugin>`; sealed `InitAsync` self-loads | core |
| `IApplication.LoadAsync` orchestration entry (walks modules) | core |
| Single `Build()` — the hosting spine builds one generic host, one container | core |
| `ApplicationHostedService : IHostedService` (StartAsync = init gate) | core |
| Per-instance file lock (replaces process-name counting) | core `ServiceHosting/InstanceLock.cs` |
| `ConfigureAppInternal(WebApplication)` seam (body swap in P5) | `Xpleria.LightFrame.Web` |
| Pre-`Build()` hook `ConfigureHost(IHostApplicationBuilder)` on `GenericService` | core |
| Host-owned web serving (model 1) **decided for P5**; module-owned (model 2) stays transitional | documented, not switched |

## Decisions (implementation-level, within the plan's authority)

1. **The spine's single `Build()` lives in `GenericService.InitApplicationAsync`** — it replaces
   `new ServiceCollection().BuildServiceProvider()` with `Host.CreateApplicationBuilder().Build()`.
   The public `IService` surface is unchanged; `ServiceFactory.Run*` signatures unchanged.
2. **`ApplicationHostedService` is registered last in the compose**, so its `StartAsync`
   (`application.InitAsync`) is the readiness gate: the host does not report started until
   initialization completes. Consumer hosted services registered via `configureServices` start
   before the init gate (registration order).
3. **Windows service + systemd come from the same path**: the spine registers
   `AddWindowsService()` and `AddSystemd()` unconditionally — both are no-ops outside their
   service context, so console/WinService/systemd never branch in framework code.
4. **BaseApplication loses its `IServiceProvider` ctor parameter** (deliberate break). The
   provider is bound exactly once post-`Build()` by the spine through an internal
   `BindServiceProvider` (core + `InternalsVisibleTo("Xpleria.LightFrame.SelfHost")` for the
   model-2 self-host path). External `IApplication`/`IApplicationContext` implementations keep
   ctor-injecting the provider themselves — no contract change for them.
5. **Console spine calls `IApplication.LoadAsync` in the load moment** (scan → parse module
   options → walk modules' `LoadAsync`). Ordering deltas vs today, both recorded here:
   - `ConfigureModule`/plugin/component load now runs before config-file init (until P4 moves
     config to compose). Module `OnBeforeInitAsync` order is preserved inside `LoadCoreAsync`.
   - Command-line options are parsed in the load moment (before module load); the old
     `InitAsync` parse point keeps working but is guarded idempotent, so a module sees one parse.
   - Under model (2) — `SelfHostModule` — nothing calls `LoadAsync`; modules self-load inside
     their `InitAsync` exactly as today. The self-host path is untouched except the ctor/binding.
6. **`ServiceStartupCoordinator`, `ServiceSignalRegistrar`, `ServiceLifecycleRunner` are deleted**:
   single-instance → `InstanceLock` (file lock per 5.2, machine-scoped, `FileShare.None`,
   sharing-violation-only detection), signals → host lifetime, stop-wait → host lifecycle.
7. **The three P1 deprecations go away in this phase** per the P2 checklist: the `Constants`
   shim (its `OptionSet`s move into `BaseApplicationOptions` verbatim), the two `[Obsolete]`
   scanner `BuildServiceProvider` fallback overloads, and their tests.
8. **Topshelf packages marked `[Obsolete]`** at the public entry points with a migration pointer
   (`AddWindowsService()`); they remain functional as compat shims.

## Gate (verified from a clean tree, after the items above were implemented)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution incl. examples) | **0 errors, 38 warnings** — see baseline below |
| `dotnet test -c Release` | **18/18 passed** (5 scanner + 6 BuildConfiguration + 3 load-moment + 3 instance-lock + 1 readiness-gate/deadlock) |

**Warning baseline after P2** (Release Rebuild, counts are findings per TFM):

| Diagnostic | Count (per TFM) | Owner |
|---|---|---|
| S2139 | 18 | Phase 6 (logging/observability — execution numbering; the plan's Phase 4) |
| S6444 | 6 | Phase 3 (input handling) |
| MA0009 | 6 | Phase 3 (configuration/input handling) |
| S4036 | 4 | Phase 5 (web/process launching) |
| S1133 | 4 (2 sites: the two `[Obsolete]` Topshelf `ServiceFactory` classes; removal at the next major) | deliberate deprecations |

Delta vs the P1 baseline (66): MA0134 (16) and S3881 (8) fixed in P2-owned code (discarded
fire-and-forget tasks; `IDisposable` no longer re-declared on the derived services), S1699 (2)
suppressed with justification in `SelfHostApplication` (deliberate ctor virtual — see the
analyzer-fixes bullet below), S1133 moved from the removed Constants/scanner deprecations to the
Topshelf deprecations.

## What landed

- `ILoadableElement` (Abstractions) with default interface members; `IModule` and `IApplication`
  now extend it. `BaseModule<TComponent,TPlugin>` implements single-flight `LoadAsync`
  (`IsLoaded`, cached task, fault cached and never retried) and its sealed `InitAsync` self-loads.
  `BaseApplication` implements `LoadAsync` (scan → parse module options → walk modules).
- The spine: `GenericService<TApplication>` is now a thin adapter over the generic host — compose
  onto `Host.CreateApplicationBuilder()`, one `Build()`, provider bound to the application once
  post-`Build()` (`BaseApplication.BindServiceProvider`, internal; `InternalsVisibleTo` for
  SelfHost + Tests), load moment, then start via `ApplicationHostedService : IHostedService`
  (StartAsync = `InitAsync` = the readiness gate; registered last so consumer hosted services
  start before the init gate). `StopAsync` stops the host; host `ApplicationStopped` surfaces as
  the service's `Stopped` event. `ServiceStartupCoordinator`, `ServiceSignalRegistrar` and
  `ServiceLifecycleRunner` are deleted — signals and shutdown are the host's.
- `InstanceLock` (per-instance file lock, machine-scoped dir, `FileShare.None`, sharing-violation-
  only contention detection) replaces process-name counting in `ServiceFactory.RunAsync` and
  `CloudService.RunAsync`.
- Pre-`Build()` hook: `GenericService.ConfigureHost(IHostApplicationBuilder)` — the replacement
  for the module-level `ConfigureHost(IWebHostBuilder)` on the modernized path (which stays on
  `SelfHostModule` for the transitional model-2 path).
- `ConfigureAppInternal(Microsoft.AspNetCore.Builder.WebApplication)` seam added to
  `Xpleria.LightFrame.Web.WebApplication` — signature only; P5 body-swaps the pipeline into it.
- Deprecations removed: the `Constants` shim (its two `OptionSet` switches moved verbatim into
  `BaseApplicationOptions`), the two obsolete scanner `BuildServiceProvider` fallback overloads,
  and their tests (`ConstantsTests`, `ConstantsCollection`, the scanner fallback pin).
- Windows service + systemd come from the same host path: the spine references
  `Microsoft.Extensions.Hosting(.WindowsServices/.Systemd)` (net8: 8.0.1, net10: 10.0.12) and
  registers `AddWindowsService()`/`AddSystemd()` unconditionally — both no-op outside their
  service context, so console/WinService/systemd never branch in framework code. Runtime service
  installs are not exercised here (no service host on this machine); recorded as such.
- Topshelf entry points `[Obsolete]` with the generic-host migration pointer; the Topshelf
  package's own internal use is pragma'd.
- Analyzer fixes in P2-owned code: fire-and-forget `Task.Run`/`host.RunAsync`/`SendAsync` calls
  discarded (`_ =`, MA0134), `IDisposable` re-declaration removed from the four derived services
  (S3881), `System.Threading.Lock` for the load gates on net9+ (MA0158).

## Behavior deltas (recorded, both intentional)

1. **Console path ordering**: the load moment (module `ConfigureModule`/plugin/component loads)
   now runs after compose+`Build()` and before the application's config-file init (which stays in
   `InitAsync` until P4). Parse-before-load order is preserved (options are parsed inside
   `LoadAsync` first); config-file init still precedes module *init*. Model-2 (self-host) is
   untouched: modules self-load inside `InitAsync` exactly as before.
2. **Console default logging provider set**: the host builder's default providers are cleared
   (`builder.Logging.ClearProviders()`) so LightFrame logging owns the providers as before.
3. `Started` still fires only after initialization completes; host stop now also fires `Stopped`
   (via `ApplicationStopped`), so waiters observe both programmatic and signal-driven stops.
4. Host.CreateApplicationBuilder also exposes `IConfiguration`/`IHostEnvironment` etc. in the
   container — new capabilities of the generic-host path; LightFrame's own paths configuration
   still comes from `DefaultConfiguration.BuildConfiguration`.

## Where P3 starts

P3 (Module lifecycle & DI discovery) consumes `IAssemblySource` (P0), `ILightFramePaths` (P1)
and the load moment (P2): scanner reads folders from the seam, per-module providers preserved,
Scrutor populates, plugin ALC, `AppDomain.AssemblyResolve` hooks dropped (the spine and
`CloudService` still register them), `~/.nuget/packages` probe dropped.
