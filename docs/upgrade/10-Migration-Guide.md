# Level 10 — Migration Guide

Ordered, phase-by-phase migration from the current codebase to the state described in Levels 0–9.
This guide is **self-consistent** (the previous version contradicted itself — e.g. "remove
net10.0" then "fix net9.0→9.x", and both kept and abolished `Constants`). Here every phase has one
decision.

> **Big-picture sequencing principle:** change the **build + hosting foundation** first (phases
> 0–1), because everything else (DI, config, logging, web) slots onto the generic host and CPM.
> Config and web are additive (phases 3, 5) so existing consumers keep working during the move.

---

## Phase 0 — Foundation & build (Level 0)

**Goal:** reproducible build, current TFMs, no version-pin bug, modern analyzers. No behavior change.

1. Add `Directory.Packages.props`, `Directory.Build.props`, `Directory.Build.targets`,
   `global.json` (SDK `10.0.400`) at the repo root; port existing properties/versions.
2. **Set `TargetFrameworks` = `net8.0;net10.0`** for libraries, `net10.0` for tests.
   **Decision:** drop net6/net7/net9 (all EOL or will be by Nov 2026). net8 stays for compat until
   it leaves support; net10 (active LTS) is primary.
3. **Fix the version-pin bug:** stop mapping net9/net10 → `MicrosoftFrameworkPkgVer=8.0.0`. Pin
   `Microsoft.Extensions.*` per TFM (net8 → 8.0.x, net10 → 10.0.12) via CPM conditions.
4. Replace `StyleCop.Analyzers 1.2.0-beta.556` with Meziantou 3.0.290 + Roslynator 5.0.0 +
   Sonar 10.35.0 (keep NetAnalyzers 10.0.400). Remove the `SA1210` `NoWarn`.
5. Move Release pack/symbol targets out of `common.prod.props` into
   `Directory.Build.props`/`.targets`; delete the `build/` folder and the `src`/`test`
   `Directory.build.*` shims.
6. **Gate:** `dotnet build /t:Rebuild` clean on net8+net10, Release warnings-as-errors.

---

## Phase 1 — Host on the generic host (Level 5)

**Goal:** services/hosting run on `Microsoft.Extensions.Hosting`; single-instance is a mutex;
signals are handled by the host. Highest-leverage step — DI, logging, config, and web all mount
on it.

1. Add `Microsoft.Extensions.Hosting` (+ `.WindowsServices`/`.Systemd`) 10.0.12.
2. Rewrite `ServiceFactory.RunAsync<TService>` to `Host.CreateApplicationBuilder`; keep the public
   signature as a shim. Add `BackgroundService`/`IHostedService` adapter (`ApplicationHostedService`,
   Level 5) that calls `IApplication.InitAsync`/`ShutdownAsync`.
3. Replace `ServiceStartupCoordinator.EnsureSingleInstance` process-name counting with a named
   `Mutex`.
4. Fold `ServiceSignalRegistrar`/`ServiceLifecycleRunner` into the host (Ctrl+C/SIGTERM/service stop).
5. Make `GenericService<...>`/`ApplicationService` thin adapters over `IHostedService` (resolve
   `TApplication` from DI, not `new()`).
6. **Gate:** console + Windows service + systemd run off one host path; graceful shutdown works.

---

## Phase 2 — Abstractions & DI (Levels 1, 2)

**Goal:** contracts free of legacy dependencies; discovery safe for trim/AOT.

1. Remove `Mono.Options` from `IModule`/`IOptionsProvider` (Level 1); modules read args via
   `IConfiguration`.
2. Swap `ScanRegistrations<TType>` from `Assembly.LoadFrom`+`GetTypes()` to
   **`MetadataLoadContext`** inspection + **Scrutor 7.0.0** registration; add
   `System.Reflection.MetadataLoadContext` to CPM.
3. Remove the `AppDomain.CurrentDomain.AssemblyResolve` hooks (core/Topshelf/Cloud); replace with
   scoped `ModuleLoadContext` resolving or delegate discovery (Level 2).
4. Delete the DEBUG `~/.nuget/packages` probing path in `AssemblyResolver`.
5. **Gate:** discovery finds modules/components/plugins without loading assemblies into the
   default ALC; one bad assembly is isolated; net8+net10 build clean. (Runtime-reload ALC-only if
   that requirement materializes — see Level 2).

---

## Phase 3 — Configuration system (Level 3)

**Goal:** the Modular Configuration System from `.NET-Config-System.md`, additive.

1. Add **`Xpleria.LightFrame.Configuration`** (net8;net10) with `IConfigRoot`, `IComponentConfig`,
   `ConfigFileFormat`, `ConfigLifecycleManager` (real `System.Text.Json`/`YamlDotNet` bodies —
   not stubs), `IOptions` binding + `AddYamlFile` provider (YAML behind the `.Yaml` extension).
2. Add `IApplicationContext.Root` (`IConfiguration`) built by `BaseApplication` from the config
   root; keep old `DevConfigStore`/`UserSettingsStore` for compat.
3. Mark static `Constants` `[Obsolete]`; new code reads layout from the config package.
4. Move `-c/--constants`, `-i/--instance` from `Mono.Options` to `System.CommandLine 2.0.12` /
   `IConfiguration` command-line provider.
5. Keep `Xpleria.LightFrame.NewtonsoftJson` as the compat package for the legacy store; migrate
   serialization to `System.Text.Json`.
6. **Gate:** create/quarantine/regenerate + `IOptions`/`IOptionsMonitor` reload verified (Level 8);
   old store consumers still build.

---

## Phase 4 — Logging & observability (Levels 4, 7)

**Goal:** structured logging on the host; opt-in metrics/tracing/health.

1. Move provider wiring from static `LightFrameLogging.Configure` to `builder.Logging`; drive
   filter levels from the `Logging` config section (drop `AddFilter("*", Trace)`).
2. Add `Microsoft.Extensions.Logging.Analyzers`; fix ordinal/non-constant templates.
3. Add **`Xpleria.LightFrame.Observability`** (OpenTelemetry 1.19.1 + health checks 10.0.12):
   `ActivitySource`/`Meter`, `/health` via `LightFrameHealthCheck` (backed by
   `IApplicationContext`), OTLP export.
4. Add `Xpleria.LightFrame.Logging.Serilog` (`Serilog.Extensions.Hosting 10.0.0`) alongside the
   existing `AddLightFrameNLog`.
5. **Gate:** structured logs carry `TraceId`/`SpanId`; `/health` reflects real framework state;
   core packages have zero observability deps.

---

## Phase 5 — Web stack (Level 6)

**Goal:** minimal APIs + `System.Text.Json` SignalR + `MapStaticAssets`.

1. Re-type `WebModule`/`SelfHostModule`/`CloudModule` composition from `IApplicationBuilder` to
   `WebApplication` (keep the single `ConfigureAppInternal` point).
2. Drop `AddNewtonsoftJsonProtocol` + `SignalR.Protocols.NewtonsoftJson`; keep the wire contract
   via explicit `AddJsonProtocol` options (string-enums, ignore-null, UTC).
3. Replace `UseStaticFiles(EmbeddedFileProvider)` with `MapStaticAssets`; keep SPA fallback
   (`MapFallbackToFile`).
4. `SettingsHub`/`WebApplication` read settings through `IOptionsMonitor<TSettings>` (Phase 3).
5. **Gate:** hubs reachable, SPA fallback + assets work, MVC/SignalR mappings carry over
   (`SignalRMapping<THub>`/`MvcRouteMapping` already target `IEndpointRouteBuilder`).

---

## Phase 6 — Testing, packaging & CI (Levels 8, 9)

**Goal:** trustworthy releases.

1. Migrate tests to xunit.v3 + coverlet on net10; add `Config.Tests`, `Web.Tests`,
   `IntegrationTests` (`WebApplicationFactory` + Testcontainers 4.15.0); enforce coverage gates
   (fix the duplicated `ReportGeneratorPkgVer`).
2. Add GitVersion (or NB.GitVersioning `version.json`); delete hardcoded `Version=0.1.3`.
3. Enable `EmbedUntrackedSources`, `ContinuousIntegrationBuild`, repo metadata; keep snupkg.
4. Wire pack + publish (NuGet.org on `release/`/tag) + Dependabot into `bitbucket-pipelines.yml`
   (or mirror to GitHub Actions).
5. **Gate:** `dotnet test` green, coverage threshold enforced, deterministic reproducible packages
   signed with symbols; net8+net10 artifacts published.

---

## Rollout summary table

| # | Phase | Level | Risk | Additive? |
|---|-------|-------|------|-----------|
| 0 | Foundation/build | 0 | Low | No (refactor) |
| 1 | Hosting on generic host | 5 | **High** | No |
| 2 | Abstractions + DI/assembly | 1, 2 | Medium | No |
| 3 | Modular config system | 3 | Medium | **Yes** (new package) |
| 4 | Logging + observability | 4, 7 | Low | Mostly yes |
| 5 | Web stack (minimal APIs) | 6 | Medium | No |
| 6 | Testing, packaging, CI | 8, 9 | Low | Yes |

**Compatibility guarantees during migration:** existing consumers referencing
`Xpleria.LightFrame` (store config, `ServiceFactory.Run`, `Mono.Options`-based args, Topshelf)
keep compiling because the public entry points stay as shims (deprecated, not removed) until the
next major version. New code uses the modern surface. The `NewtonsoftJson` compat package
absorbs the legacy store/serialization so no consumer is forced to migrate all at once.

---

## Final verification checklist

- [ ] net8.0 + net10.0 build green, Release `TreatWarningsAsErrors`, analyzers clean, no version-pin bug.
- [ ] `dotnet test` green; config lifecycle + reload, DISCOVERY isolation, lifecycle ordering,
      hub/SPA, and health checks covered.
- [ ] No `Assembly.LoadFrom`/`AppDomain.AssemblyResolve`/`Mono.Options`/`Newtonsoft.Json`/Topshelf
      in the modern production paths (compat packages only, `[Obsolete]`).
- [ ] Modular config (`IConfigRoot`/`IComponentConfig`/create/quarantine/regenerate) per spec.
- [ ] Single-instance via mutex; generic-host Windows service + systemd both work.
- [ ] Deterministic, SourceLinked, GitVersioned packages published to NuGet.