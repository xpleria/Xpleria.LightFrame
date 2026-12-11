# Progress — Phase 2: Hosting spine, load moment, ownership

> Status: **P2's original gate remains complete. A-008's latest implementation delays Stopped until host/application shutdown completes, cancels pending startup/initialization, and retains the service and single-instance lock until any non-cooperative operation settles; final independent re-audit found no blocking A-008/A-009 defect; one non-blocking cancellation-callback delay risk is recorded in the follow-up below. Windows-service/systemd install and shutdown remain unverified end-to-end. P3 (module lifecycle & DI discovery) is complete — see Progress-Phase-3.md.**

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

## Later warning-cleanup follow-up (2026-10-27)

The S1699 constructor-call suppression recorded above was later removed. `SelfHostApplication.ConfigureSettings` now runs once at the start of `ConfigureApp`, after derived construction and before pipeline setup. The default `SelfHostSettings` is initialized without calling its virtual setter. Constructor/resource initialization for `WebSettings.WebRootNamespace`, `BaseElement.Name`, and `JsonConfig.Schema` now writes base backing state directly while retaining the public virtual property surfaces. Derived setter overrides no longer intercept base-constructor/resource initialization; record this behavior change in pre-stable release materials.

The regression tests in `test/Xpleria.LightFrame.Tests/ConstructorVirtualDispatchTests.cs` verify these paths; all 12 focused test executions passed across net8.0 and net10.0. The cleared Release scan reports MA0056=0. This follow-up does not rewrite the historical P2 baseline above.

## Later warning-cleanup follow-up — group 53 (2026-10-27)

Group 53 removes the four remaining S2326 findings from the core and Topshelf application-specific `ServiceFactory` overloads. The unused `TApplicationDevConfig` parameter was removed; because `Run<TService>` and `RunAsync<TService>` already exist, the application-specific entry points are now named `RunApplication<TApplication>` and `RunApplicationAsync<TApplication>`. This is a pre-stable source-compatibility change; no packages have been published. The API-shape tests pin the one-parameter methods and absence of the old two-parameter overloads in both the core and Topshelf factories; the test project references Topshelf for this reflection check.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports S2326=0 and 89 unique warning locations (S1133=4, S6678=85). Group 50's re-review passed. Group 51's narrowly scoped re-review passed, confirming the comments are behavior-neutral; the earlier needs_changes result was only cumulative-diff scope. Group 53's initial review passed; its Topshelf-coverage suggestion is implemented, and the expanded group review also passed with no blocking issues.

## Later warning-cleanup follow-up — group 54 (2026-10-27)

Group 54 resolves two suppressed S6678 findings in `LegacyConfigMigrator`: log-template placeholders changed from `{key}`, `{relativePath}`, and `{section}` to PascalCase. Rendered messages are unchanged, but structured logging property keys are now `Key`, `RelativePath`, and `Section`; downstream structured-log consumers can observe that casing change. No in-repo tests or docs reference the prior keys; no package has been published. The S6678 suppression remains until the other findings are addressed.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 87 unique warning locations (S1133=4, S6678=83), down two S6678 locations. Group 54's independent review passed with no issues and no edits.

## Later warning-cleanup follow-up — group 55 (2026-10-27)

Group 55 fixes two suppressed S6678 findings in `CloudApplication.CheckModuleForConflicts`: `{module}` became `{Module}`, and `{loadedModule}` became `{LoadedModule}`. Rendered messages are unchanged; structured property keys change case. The developer and agent best-practices examples now use PascalCase structured placeholders. S6678 remains suppressed until the remaining findings are handled.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 85 unique warning locations (S1133=4, S6678=81), down two S6678 locations. The agent best-practices JSON validates and `git diff --check` is clean. Group 55's independent review passed; the structured property-key casing change is documented and no edits were requested.

## Later warning-cleanup follow-up — group 56 (2026-10-27)

Group 56 resolves three suppressed S6678 findings in the SelfHost logging paths. `SelfHostApplication` placeholders changed `{assembly}`→`{Assembly}` and `{webRootNamespace}`→`{WebRootNamespace}`; `SelfHostModule<TComponent,TPlugin>` changed `{module}`→`{Module}` and `{url}`→`{Url}`. Rendered messages are unchanged; structured property keys change case. The cleared scan has no remaining S6678 findings in either changed source file; the global suppression remains pending the other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 82 unique warning locations (S1133=4, S6678=78), down three S6678 locations. Group 56's independent review passed with no issues; the structured-property casing impact is recorded.

## Later warning-cleanup follow-up — group 57 (2026-10-27)

Group 57 resolves two suppressed S6678 findings in `ConsoleComponent` by changing `{name}` to `{Name}` in the already-initialized error and initialization trace templates. Rendered messages are unchanged; the structured property key changes case. No in-repo tests reference those message strings; the S6678 suppression remains pending the other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 80 unique warning locations (S1133=4, S6678=76), down two S6678 locations. No S6678 remains in `ConsoleComponent.cs`. Group 57's scoped independent review passed. The reviewer noted an unrelated constructor-accessibility hunk in the cumulative staged file; it is outside group57.

## Later warning-cleanup follow-up — group 58 (2026-10-27)

Group 58 resolves two suppressed S6678 findings in `SettingsHub` by changing `{userSettingsFullyQualifiedName}` to `{UserSettingsFullyQualifiedName}` and `{error}` to `{Error}` in the settings-update error templates. Rendered messages are unchanged; structured property keys change case. No in-repo tests reference these messages, and the cleared scan has no S6678 remaining in `SettingsHub.cs`. The S6678 suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 78 unique warning locations (S1133=4, S6678=74), down two S6678 locations. Group 58's scoped independent review passed; no edits were requested.

## Later warning-cleanup follow-up — group 59 (2026-10-27)

Group 59 resolves two suppressed S6678 findings in `WebApplication` by changing `{moduleFullName}` to `{ModuleFullName}`, `{conflictingModuleFullName}` to `{ConflictingModuleFullName}`, and `{message}` to `{Message}` in two log templates. Rendered messages are unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `WebApplication.cs`; downstream structured-log consumers expecting the old lowercase property keys may need adjustment. The global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 76 unique warning locations (S1133=4, S6678=72), down two S6678 locations. Group 59's scoped independent review passed; the downstream structured-log property-key compatibility consideration is recorded.

## Later warning-cleanup follow-up — group 60 (2026-10-27)

Group 60 resolves two suppressed S6678 findings in `BaseModule` by changing `{name}` to `{Name}` and `{module}` to `{Module}` in initialization and service-configuration log templates. Rendered messages are unchanged; structured property keys change case, so downstream consumers matching them case-sensitively may need adjustment. The cleared scan has no S6678 remaining in `BaseModule.cs`; the global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 74 unique warning locations (S1133=4, S6678=70), down two S6678 locations. Group 60's scoped independent review passed; downstream case-sensitive structured-log consumers may need to account for the key casing changes.

## Later warning-cleanup follow-up — group 61 (2026-10-27)

Group 61 resolves six suppressed S6678 findings in `LogHub`: each of its severity-specific methods now uses the PascalCase `{Message}` placeholder instead of `{message}`. The logger argument and rendered text are unchanged; the structured property key changes case, so downstream consumers matching that key case-sensitively may need adjustment. The cleared scan has no S6678 remaining in `LogHub.cs`; the global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 68 unique warning locations (S1133=4, S6678=64), down six S6678 locations. Group 61's scoped independent review passed; the case-sensitive structured-key compatibility impact is recorded.

## Later warning-cleanup follow-up — group 62 (2026-10-27)

Group 62 resolves two suppressed S6678 findings in `WebModule<TComponent,TPlugin>`: `{module}`→`{Module}`, and `{pluginFullName}` / `{conflictingPluginFullName}`→`{PluginFullName}` / `{ConflictingPluginFullName}`. Logger arguments and rendered text are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. The cleared scan has no S6678 remaining in `WebModule`2.cs`; the global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 66 unique warning locations (S1133=4, S6678=62), down two S6678 locations. Group 62's scoped independent review passed; downstream case-sensitive structured-log consumers may need to update their property-key matches.

## Later warning-cleanup follow-up — group 63 (2026-10-27)

Group 63 resolves two suppressed S6678 findings in `ConstantsInitializer` by changing `{file}` to `{File}` and `{message}` to `{Message}` in the constants-file error logs. Rendered messages are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. The cleared scan has no S6678 remaining in `ConstantsInitializer.cs`; the global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 64 unique warning locations (S1133=4, S6678=60), down two S6678 locations. Group 63's scoped independent review passed; the downstream structured-property key casing impact is documented.

## Later warning-cleanup follow-up — group 64 (2026-10-27)

Group 64 resolves two suppressed S6678 findings in `InstanceLock` by changing `{instance}`→`{Instance}`, `{lockPath}`→`{LockPath}`, and `{message}`→`{Message}` in lock-acquisition error logs. Rendered messages and argument ordering are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. No test source references these log messages. The cleared scan has no S6678 remaining in `InstanceLock.cs`; the global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 62 unique warning locations (S1133=4, S6678=58), down two S6678 locations. Group 64's scoped independent review passed; downstream case-sensitive structured-log consumers may need to account for the renamed keys.

## Later warning-cleanup follow-up — group 65 (2026-10-27)

Group 65 resolves four suppressed S6678 findings in `ConsolePlugin`: `{plugin}`→`{Plugin}` in enable/disable failure logs and `{name}`→`{Name}` in initialization logs. Rendered messages are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. The cleared scan has no S6678 remaining in `ConsolePlugin.cs`; the global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 58 unique warning locations (S1133=4, S6678=54), down four S6678 locations. Group 65's scoped independent review passed; the structured-property key casing impact is documented.

## Later warning-cleanup follow-up — group 66 (2026-10-27)

Group 66 resolves three suppressed S6678 findings in `DefaultConfiguration`: `{message}`→`{Message}` for command-line parsing errors; `{assembly}`→`{Assembly}` plus `{message}`→`{Message}` for skipped assemblies; and `{type}`→`{Type}` plus `{message}`→`{Message}` for skipped component configs. Rendered messages and arguments are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. The cleared scan has no S6678 remaining in `DefaultConfiguration.cs`; the global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 55 unique warning locations (S1133=4, S6678=51), down three S6678 locations. Group 66's scoped independent review passed for the S6678 changes. The reviewer also noted the cumulative `cmdLineDict` `StringComparer.Ordinal` hunk; that is a prior group45 change already reviewed separately.

## Later warning-cleanup follow-up — group 67 (2026-10-27)

Group 67 resolves seven suppressed S6678 findings in `GenericService<TApplication>`: six `{message}` placeholders changed to `{Message}`, and `{minWorker}` changed to `{MinWorker}`. Logger arguments and rendered text are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. The cleared scan has no S6678 remaining in `GenericService`1.cs`; the global suppression remains pending other findings.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 48 unique warning locations (S1133=4, S6678=44), down seven S6678 locations. Group 67's scoped independent review passed; the structured-property casing impact is documented.

## Later warning-cleanup follow-up — group 68 (2026-10-27)

Group 68 resolves five suppressed S6678 findings in the first half of `BaseModule<TComponent>`'s lifecycle logging. `{name}`→`{Name}`, `{message}`→`{Message}`, and `{count}`→`{Count}` across shutdown, configuration, initialization, and loaded-component-count messages. Rendered messages and arguments are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. Five other S6678 findings remain later in `BaseModule`1.cs` and are not part of this group.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 43 unique warning locations (S1133=4, S6678=39), down five S6678 locations. Group 68's scoped independent review passed; downstream consumers of the structured keys may need to update case-sensitive matches.

## Later warning-cleanup follow-up — group 69 (2026-10-27)

Group 69 resolves the five remaining suppressed S6678 findings in `BaseModule<TComponent>`: `{name}`→`{Name}` in component-loading, setup, and service-provider trace logs; `{name}` / `{message}`→`{Name}` / `{Message}` in component setup and service-provider error logs. Rendered messages and arguments are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. The cleared scan now has no S6678 remaining in `BaseModule`1.cs`.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 38 unique warning locations (S1133=4, S6678=34), down five S6678 locations. Group 69's scoped independent review passed; the structured-property casing impact is documented.

## Later warning-cleanup follow-up — group 70 (2026-10-27)

Group 70 resolves five suppressed S6678 findings in the first half of `BaseModule<TComponent,TPlugin>`'s plugin lifecycle logs: `{plugin}`→`{Plugin}`, `{name}`→`{Name}`, and `{message}`→`{Message}` across disable, configuration, and initialization. Logger arguments and rendered messages are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. Six other S6678 findings remain later in `BaseModule`2.cs` and are not part of this group.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 33 unique warning locations (S1133=4, S6678=29), down five S6678 locations. Group 70's scoped independent review passed; the structured-property casing impact is documented.

## Later warning-cleanup follow-up — group 71 (2026-10-27)

Group 71 resolves the six remaining suppressed S6678 findings in `BaseModule<TComponent,TPlugin>`: `{name}`→`{Name}` and `{message}`→`{Message}` in plugin initialization, setup, loading, and service-provider logs. Logger arguments and rendered messages are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. The cleared scan now has no S6678 remaining in `BaseModule`2.cs`.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 27 unique warning locations (S1133=4, S6678=23), down six S6678 locations. Group 71's scoped independent review passed; the structured-property casing impact is documented.

## Later warning-cleanup follow-up — group 72 (2026-10-27)

Group 72 resolves five suppressed S6678 findings in `BaseApplication.cs`: the component-schema error log and all four `NotifyAsync` severity branches change `{message}`→`{Message}`. Logger arguments and rendered text are unchanged; the structured property key changes case, so downstream case-sensitive consumers may need adjustment. Eighteen other S6678 findings remain in the file and are outside this group.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 22 unique warning locations (S1133=4, S6678=18), down five S6678 locations. Group 72's scoped independent review passed; the structured-property casing impact is documented.

## Later warning-cleanup follow-up — group 73 (2026-10-27)

Group 73 resolves six suppressed S6678 findings in `BaseApplication.UpdateConfigFileAsync`: all six `{fileName}` placeholders become `{FileName}` in config-file update, access, path-validation, and serialization-error logs. Logger arguments and rendered messages are unchanged; the structured property key changes case, so downstream case-sensitive consumers may need adjustment. Twelve other S6678 findings remain in `BaseApplication.cs` outside this group.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 16 unique warning locations (S1133=4, S6678=12), down six S6678 locations. Group 73's scoped independent review passed; downstream consumers using case-sensitive `fileName` property matches may need to update them.

## Later warning-cleanup follow-up — group 74 (2026-10-27)

Group 74 resolves three suppressed S6678 findings in `BaseApplication.InitModulesAsync`: `{module}`→`{Module}` in module initialization and conflict logs, and `{message}`→`{Message}` in the module initialization error log. Logger arguments and rendered messages are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. Nine other S6678 findings remain in `BaseApplication.cs` outside this group.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 13 unique warning locations (S1133=4, S6678=9), down three S6678 locations. Group 74's scoped independent review passed; downstream case-sensitive log queries may need to account for the changed structured keys.

## Later warning-cleanup follow-up — group 75 (2026-10-27)

Group 75 resolves three suppressed S6678 findings in the `BaseApplication` scan/startup logs: `{count}`→`{Count}` for scanned module and plugin totals, and `{instance}`→`{Instance}` for the application instance. Logger arguments and rendered messages are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. Six other S6678 findings remain in `BaseApplication.cs` outside this group.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 10 unique warning locations (S1133=4, S6678=6), down three S6678 locations. Group 75's scoped independent review passed; structured-property casing impacts are documented.

## Later warning-cleanup follow-up — group 76 (2026-10-27)

Group 76 resolves two suppressed S6678 findings in `BaseApplication.ReadConfigStoreAsync`: `{fileName}`→`{FileName}` in the trace messages for a missing config file and an empty config file. Logger arguments and rendered messages are unchanged; the structured property key changes case, so downstream case-sensitive consumers may need adjustment. Four other S6678 findings remain in `BaseApplication.cs` outside this group.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 8 unique warning locations (S1133=4, S6678=4), down two S6678 locations. Group 76's scoped independent review passed; downstream case-sensitive consumers may need to update the structured property key.

## Later warning-cleanup follow-up — group 77 (2026-10-27)

Group 77 resolves the four remaining suppressed S6678 findings in `BaseApplication.cs`: module shutdown `{name}`/`{message}`→`{Name}`/`{Message}`, application initialization `{message}`→`{Message}`, and the two config-store subscriber exception templates `{message}`→`{Message}`. Logger arguments and rendered messages are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. The cleared full-solution scan now has S6678=0.

Debug and Release rebuilds succeeded with 0 errors and 8 existing S1133 warnings; both full test runs passed 269/269 across net8.0 and net10.0. The cleared Release scan reports 4 unique warning locations (S1133=4, S6678=0), down four S6678 locations. Group 77's scoped independent review passed; downstream consumers may need to account for changed `Name`/`Message` property-key casing.

## Remaining active warnings — S1133 (2026-10-27)

The suppression-cleared full-solution scan after group77 has S6678=0 and four unique S1133 locations: `LightFrameLogging.Configure` (`LightFrameLogging.cs:31`), `DefaultConfiguration.AddApplication<TApplication>` (`DefaultConfiguration.cs:37`), and the two Topshelf `ServiceFactory` classes (`Xpleria.LightFrame.Topshelf/ServiceFactory.cs:29`, `Xpleria.LightFrame.SelfHost.Topshelf/ServiceFactory.cs:19`). Every S1133 is on an intentional `[Obsolete]` marker whose message names a next-major removal. The logging property remains read by production bootstrapping code; the DI shim is a public API cited in docs; the Topshelf classes are functional entry points still tested/documented. Stripping the attributes would hide deprecation guidance, while deleting the APIs/packages now changes the supported source/hosting surface. No source removal or S1133 suppression was made. **Owner decision (2026-10-27): defer removal because internal projects may depend on these APIs. Keep the APIs, existing deprecation markers, and visible S1133 warnings; do not suppress them.** The remaining warnings are deferred API-removal work, not untried analyzer fixes.

## Final warning-policy follow-up (2026-10-27)

After the group77 suppression-cleared scan reported no analyzer diagnostics for the nine IDs then present in the custom project-wide `NoWarn` list, that list was removed from `Directory.Build.targets`: MA0002, MA0011, MA0056, MA0074, S108, S1854, S2326, S6580, and S6678. `WarningsNotAsErrors` now contains only S1133. Standard Debug and Release rebuilds after the removal both succeeded with 0 errors and 8 S1133 warning instances (four unique locations per TFM); both full test runs passed 269/269. A fresh NoWarn-cleared Release scan matches the standard build: S1133=4 unique locations, S6678=0. Narrow, purpose-specific source pragmas remain where documented; no custom project-wide analyzer `NoWarn` IDs remain. Owner decision (2026-10-27) is to defer removing the four APIs because internal projects may depend on them; keep their S1133 warnings visible and unsuppressed. See `agent-docs/Warning-Cleanup-OpenItems.md` §3.

## Modernization-audit remediation follow-up — A-008 (2026-10-27)

At the initial point-1 remediation snapshot, `ServiceFactory.RunAsync` subscribed to the service's `Stopped` event before `StartAsync` and retained event completion in a `TaskCompletionSource`, closing the event-before-subscribe race without changing the `IService` API. The first independent audit later found that `RunAsync` could still block if startup or initialization remained pending after stop. The current fix and verification are recorded in the independent-audit follow-up below.

`ServiceFactoryStopWaitTests.RunAsync_Completes_WhenServiceStopsDuringInitialization` drives the production runner with a test `IService` that emits `Stopped` before initialization waiting returns. It timed out before the initial subscribe-before-start patch and was separately re-run against unmodified HEAD `148d794`, where it timed out as expected; it passes with the current source. Debug and Release whole-solution rebuilds both passed with 0 errors and 8 existing S1133 warning instances; the full checked-in MTP suite passed 273/273 in each configuration across net8.0/net10.0. Runtime Windows-service/systemd installation/shutdown remains unverified. See `agent-docs/modernization-audit/README.md` for the full ordered follow-up and `snapshots.md` for command output summaries.

## Independent audit follow-up — A-008 stop during pending work (2026-10-27)

The first independent audit found that the initial fix did not release `RunAsync` when the service emitted `Stopped` while startup or initialization was still pending. `ServiceFactory.RunAsync` now races both operations against the stop signal; it returns on stop rather than waiting for a possibly non-terminating operation, observes a later fault from that operation, and removes the event handler in `finally`.

`RunAsync_Completes_WhenStoppedBeforeInitializationCompletes` failed before the race fix. `RunAsync_Completes_WhenStoppedBeforeStartupCompletes` was mutation-checked: removing only the startup race caused a timeout, and the production source was restored byte-identically afterward. The complete tests pass on net8.0/net10.0. Debug and Release whole-solution rebuilds passed with 0 errors and 8 existing S1133 warning instances; the exact MTP full-suite command passed 277 tests, 0 failed, 0 skipped in both configurations. The second audit found a test-role attribution ambiguity, now corrected; a final independent audit is pending. Windows-service/systemd installation/shutdown remains unverified.

## Independent audit round 2 — A-008 test-role clarification (2026-10-27)

The reviewer reported that A-008 and A-009 appear resolved in source, but found that the README attributed the pending-initialization test to the original event-before-subscription defect. That is corrected: `RunAsync_Completes_WhenServiceStopsDuringInitialization` pins the lost-event ordering by creating a completed initialization task, raising `Stopped`, then returning the task; separate tests pin a still-pending initialization and startup. Running the original regression against HEAD `148d794` failed with the expected `TimeoutException`; the working production source was restored byte-identically. The round-2 Release/Debug rebuilds passed with 0 errors and 8 existing S1133 warning instances; the full MTP suite passed 277/277 in both configurations across net8.0/net10.0. A final independent audit was pending at that snapshot.

## Independent audit round 3 — stop completion and ownership (2026-10-27)

The third audit found `GenericService.StopAsync` emitted `Stopped` before host/application shutdown completed, risking early runner return and instance-lock release. The fourth found pending operations could outlive service disposal and lock release when they ignored cancellation. The latest fix makes `Stopped` post-shutdown, cancels a run-scoped token, and transfers the service/CTS/instance lock to deferred cleanup while an operation remains pending; disposal and lock release occur only after that operation settles. Tests gate host shutdown, assert service retention during pending work, and verify same-instance lock contention. Focused Release/net10.0 tests passed 4/4. After deferred ownership was added, Release/Debug whole-solution rebuilds passed with 0 errors and 8 existing S1133 warnings; full MTP suites passed 279/279 each, 0 failed/skipped (net8.0 140; net10.0 139). Round 5 final independent read-only audit found no blocking A-008/A-009 defect. It noted that a synchronous cancellation callback could delay stop notification; none was identified in the reviewed diff, and no code change was made for this non-blocking suggestion. Point 2 is now authorized; points 3–6 remained recommended/unauthorized at that snapshot. CI is not a gate and no package was published.

## Modernization point 3 follow-up — host-linked cancellation coverage (2026-10-28)

Point 3 adds direct `ApplicationHostedService` cancellation coverage without changing its production behavior: `HostStartCancellation_IsForwardedToApplicationInitialization` verifies a host startup token reaches the pending application initialization and cancels the start task; `HostStopCancellation_IsForwardedToApplicationShutdown` verifies the corresponding shutdown token and pending stop task. Both pass in the complete Release and Debug suites. Windows-service/systemd installation and shutdown remain unverified end-to-end, as the phase status above states.
