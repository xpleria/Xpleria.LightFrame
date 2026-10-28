# Progress — Phase 6: Logging (Part A) & Observability (Part B)

> Status: **both parts implemented and gated.** Plan: `agent-docs/Phase-6-Plan.md`. Specs:
> `docs/upgrade/04-Logging.md` (Level 4) and `docs/upgrade/07-Observability.md` (Level 7).
> Phase 6 was split into Part A (logging, first section below) and Part B (observability, last
> section); the section order is the order they landed.

## What lands

| Item | Where |
|---|---|
| Level filters come from configuration; the `AddFilter("*", LogLevel.Trace)` default is gone. `AddLogging(IServiceCollection)` is now a shim over `AddLogging(IServiceCollection, IConfiguration?)`, which calls `logging.AddConfiguration(configuration.GetSection("Logging"))` when a configuration is supplied. With no section, the logging default (Information) applies | `DependencyInjection/DefaultConfiguration.cs` |
| The spine and self-host paths documented as already configuration-driven: **the host builder registers `AddConfiguration(builder.Configuration.GetSection("Logging"))` itself**, so no framework line is needed for it — the change that delivers it is the filter removal above. Comments record this and forbid a duplicate registration (measured: the spine test passes with and without one) | `GenericService`1.cs` (`InitApplicationAsync`), `SelfHost/Hosting/SelfHost.cs` |
| The bootstrap factory no longer opens Trace: `SetMinimumLevel(LogLevel.Information)`, still overridable by the provider hook | `Logging/LogFactory.cs` |
| `LightFrameLogging.Configure` marked `[Obsolete]` with the host-level replacement named; both framework call sites read it once behind `#pragma warning disable CS0618` so the obsolete marker is the only behaviour change | `Logging/LightFrameLogging.cs`, `DependencyInjection/DefaultConfiguration.cs`, `Logging/LogFactory.cs` |
| `ConfigureHost(IHostApplicationBuilder)` documented as the host-level logging/provider point | `GenericService`1.cs` |
| `LogFactory` gains DI-sourced overloads `GetLogger<T>(IServiceProvider)` / `GetLogger(string, IServiceProvider)`, resolving `ILoggerFactory` from the provider and falling back to the bootstrap factory | `Logging/LogFactory.cs` |
| Structured-output helper `AddLightFrameJsonConsole()` — JSON console formatter with `IncludeScopes = true` (carries the ambient `TraceId`/`SpanId` once tracing exists) and UTC timestamps; the single-line console stays the default | `Logging/LightFrameConsoleLoggingExtensions.cs` |
| Logging analyzer rules enabled in `.editorconfig`: CA2254 + CA2017 at `warning` (both clean); CA1727 + CA1848 at `suggestion` with the measured counts recorded as the reason | `.editorconfig` |
| Ordinal placeholders in log templates given named placeholders (`{Url}`, `{User}`) | `SelfHost/Hosting/SelfHost.cs` |
| New `Xpleria.LightFrame.Logging.Serilog` extension package with `AddLightFrameSerilog()` and `AddLightFrameSerilog(IConfiguration)`; the existing package name `Xpleria.LightFrame.NLog` is untouched | `src/Xpleria.LightFrame.Logging.Serilog/` |
| CPM entries `Serilog` 4.4.0, `Serilog.Extensions.Hosting` 10.0.0, `Serilog.Settings.Configuration` 10.0.1 | `Directory.Packages.props` |
| The new project added to the solution | `Xpleria.LightFrame.slnx` |

## Gate (verified)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution incl. examples, new Serilog project) | **0 errors; 28 warnings** (was 26 at the Part A baseline). Families then in `WarningsNotAsErrors`: S2139 (resolved by the follow-up at the end of this document), **S1133 6→16** (the new `[Obsolete]` on `LightFrameLogging.Configure`), S4036 |
| `dotnet test -c Release` (net8 + net10) | **181/181** (163 prior + 9 new tests × 2 TFMs: 6 in `LoggingTests`, 1 spine test, 2 Serilog) |
| Negative check 1: the level tests pin the new behaviour | Re-adding `AddFilter("*", LogLevel.Trace)` makes the 3 `LoggingTests` level tests **and** the spine test fail — **8 failures** = 4 tests × 2 TFMs — then restored |
| Negative check 2: the spine test pins the host wiring, not just the helper | Removing the spine-level `AddConfiguration` line did **not** fail any test — which is how the line was found to be **redundant** and removed (see the decisions below) |
| CA2254 / CA2017 finding count | **0 each**, measured across src+test on both TFMs (Release, `TreatWarningsAsErrors=false`) |
| `dotnet pack -c Release` | **11 `.nupkg` + 11 `.snupkg`**, including the new `Xpleria.LightFrame.Logging.Serilog.0.1.0` with its `.snupkg` |
| Plain `dotnet build` emits no packages | Verified — no `.nupkg` under `src|test|examples/**/bin` after a Release rebuild |

## Decisions recorded (with the rejected option)

- **CA1727 / CA1848 left as `suggestion`, not promoted to `warning`.** Measured: CA1727
  ("Use PascalCase for named placeholders") reports **760 lines across the two TFM legs
  (≈380 per leg)**; CA1848 ("Use LoggerMessage delegates") reports **976 (≈488 per leg)**.
  Promoting either fails the Release gate outright; using `WarningsNotAsErrors` prints ~1700
  lines per build. Both are repo-wide refactors (a PascalCase rename of every lowercase log
  placeholder; a source-generated `LoggerMessage` rewrite of every `Log*` call), not this
  phase's body swap. **The rejected option** was promoting them now — it would have turned a
  logging phase into a codebase-wide rewrite.
- **No signature change to the virtual `AddLogging` methods.** `GenericService`/`BaseModule`/
  `WebService`/`WebModule` keep `AddLogging(IServiceCollection)`; the new configuration overload
  lives on `DefaultConfiguration` and is not on the virtual path, because re-typing the virtual
  would silently bypass `WebService`'s and `WebModule`'s overrides whenever the spine called a
  2-arg version.
- **A spine-level `builder.Logging.AddConfiguration(...)` was written, measured as redundant, and
  removed.** The negative check (deleting the line, re-running) left all tests green, which showed
  `Host.CreateApplicationBuilder()`/`WebApplicationBuilder` already register
  `AddConfiguration(Configuration.GetSection("Logging"))`, so the chain feeding that section is
  enough on its own. The line was removed rather than kept as "explicit intent" — a duplicate
  registration with a comment claiming the spine owns the rules is a false claim of ownership
  (P1's one-writer rule). What actually delivers config-driven levels is the **removal of the
  Trace-everything filter**, which used to override the host's rules.
- **`ILoggingBuilder.AddConfiguration` reads the section lazily**, so registering it before the
  LightFrame configuration is chained still sees the chained values — this is why the host's
  built-in registration picks up `LightFrame_Logging__LogLevel__*` environment variables at all.

## Things a reviewer must not take on trust

- **Per-module logging collections do not read the `Logging` section.** `BaseModule.AddLogging`
  calls the parameterless `DefaultConfiguration.AddLogging(services)` (no configuration in
  scope at module compose), so a module's own provider uses the logging default plus the
  obsolete hook — it does not see `Logging:LogLevel:*`. The application/host provider does.
  Closing this needs a configuration accessor on the module compose path, which is a contract
  question (P1's "one writer per fact") and was deliberately not invented here.
- **`AddLogging(IServiceCollection, IConfiguration?)` is a public API call.** The framework
  itself reaches the configuration through the host (`builder.Logging.AddConfiguration`), not
  through this overload. The overload is the documented entry point for a consumer that calls
  `AddLogging` directly; it is exercised by tests, not by framework code.
- **The `{Url}`/`{User}` template fix is inside a `#if _WINDOWS` block that is never compiled.**
  `_WINDOWS` is not defined by any `csproj`/props/targets in the repo (grep returns nothing), so
  the two `netsh http add urlacl` diagnostics — and the `urlString` computed just above them —
  are dead code. The template change is text-only and unverifiable by build; the dead-code
  status is a separate finding, not fixed here.
- **`TraceId`/`SpanId` do not appear in logs yet.** Nothing activates tracing; the
  `AddLightFrameJsonConsole` helper enables the *scope* plumbing that Part B's correlation
  clause needs. That checklist item is Part B's, not a Part A result.
- **The Serilog package's *wiring* is tested; its *output* is not.** Two tests assert a
  `SerilogLoggerProvider` is registered by both overloads. No sink is configured in any test, so
  nothing proves a record reaches a sink — and no example wires the extension. The NLog package
  has no test at all, so it is weaker still.
- **The tree was not clean when Part A started.** P5's changes (module-signature re-types, owner
  gating, `Web/Hosting/`, `WebPipelineTests.cs`, `Progress-Phase-5.md`) were uncommitted
  in-flight work and are **not** part of Part A. `DefaultConfiguration.cs`,
  `Directory.Packages.props` and `SelfHost/Hosting/SelfHost.cs` each carry both P5 and Part A
  edits. Nothing was staged or committed.

## Test coverage audit (per Part A source file)

Run over the staged Part A file list, not over the suite — "the suite is green" does not answer
"does anything pin the file I just changed".

| Staged Part A source file | What changed | Test that pins it |
|---|---|---|
| `DependencyInjection/DefaultConfiguration.cs` | Trace filter removed; config overload added | `LoggingTests.AddLogging_WithoutConfiguration_DoesNotOpenTraceForEveryCategory`, `…_WithLoggingSectionDefault_MovesTheFloor`, `…_WithCategoryKey_RaisesOnlyThatCategory` |
| `GenericService`1.cs` | Host-config wiring comment; `ConfigureHost` logging docs | `GenericServiceSpineTests.StartAsync_LoggingSection_DrivesTheHostsLoggerFactory` (end-to-end through the real spine) |
| `SelfHost/Hosting/SelfHost.cs` | Configuration-driven comment; `{Url}`/`{User}` template names | **No test.** The comment change is inert; the template change is inside the never-compiled `#if _WINDOWS` block |
| `Logging/LogFactory.cs` | Bootstrap off Trace; DI-sourced overloads | `LoggingTests.GetLogger_WithProvider_UsesTheProvidersFactory`, `…_WithProviderLackingFactory_FallsBackToBootstrap`. The bootstrap level default itself (`Information`) is **not** directly asserted |
| `Logging/LightFrameLogging.cs` | `[Obsolete]` marker | **No test** — asserting it needs a `CS0618` pragma in the test; the marker is verified by the build (it is why S1133 rose 6→16) |
| `Logging/LightFrameConsoleLoggingExtensions.cs` | New `AddLightFrameJsonConsole` | `LoggingTests.AddLightFrameJsonConsole_EnablesScopesAndUtcTimestamps` |
| `src/Xpleria.LightFrame.Logging.Serilog/` | New package + extensions | `LoggingTests.AddLightFrameSerilog_RegistersSerilogsLoggerProvider`, `…_WithConfiguration_RegistersSerilogsLoggerProvider` |
| `.editorconfig`, `Directory.Packages.props`, `Xpleria.LightFrame.slnx` | Analyzer severities, CPM entries, project registration | Build + `dotnet pack` gates, not unit tests |

**Gaps not closed here:** `SelfHost`'s logging path (would need a live server), `LogFactory`'s
bootstrap minimum level, the `[Obsolete]` attribute, and Serilog sink output.

## Files touched by Part A

Modified: `.editorconfig`, `Directory.Packages.props`, `Xpleria.LightFrame.slnx`,
`src/Xpleria.LightFrame/DependencyInjection/DefaultConfiguration.cs`,
`src/Xpleria.LightFrame/GenericService`1.cs`, `src/Xpleria.LightFrame/Logging/LightFrameLogging.cs`,
`src/Xpleria.LightFrame/Logging/LogFactory.cs`, `src/Xpleria.LightFrame.SelfHost/Hosting/SelfHost.cs`,
`test/Xpleria.LightFrame.Tests/Xpleria.LightFrame.Tests.csproj` (Serilog project reference),
`test/Xpleria.LightFrame.Tests/GenericServiceSpineTests.cs` (spine logging test),
`docs/internal/journal.md` (living tracker: Phase 6 Part A entry, `Upgrade plan` line),
`docs/upgrade/04-Logging.md` (the CA1727 description corrected in place).

New: `src/Xpleria.LightFrame/Logging/LightFrameConsoleLoggingExtensions.cs`,
`src/Xpleria.LightFrame.Logging.Serilog/` (csproj + `LightFrameSerilogBuilderExtensions.cs`),
`test/Xpleria.LightFrame.Tests/LoggingTests.cs`, `agent-docs/Phase-6-Plan.md`, this file.

## Part B — Observability (implemented and gated)

### What lands

| Item | Where |
|---|---|
| New shipping package `Xpleria.LightFrame.Observability` (`0.1.0`): `AddLightFrameObservability(...)` on both `IServiceCollection` and `IHostApplicationBuilder`, `MapLightFrameHealth(...)` on `IEndpointRouteBuilder`, `LightFrameHealthCheck` | `src/Xpleria.LightFrame.Observability/` |
| The health check reports the framework's **own** state: modules and plugins resolved from `IApplicationContext.ServiceProvider`. `Unhealthy` when a module's load step has not completed, `Degraded` when a plugin is disabled, otherwise `Healthy`; counts plus the names of the pending/disabled elements travel in `HealthReportEntry.Data` | `LightFrameHealthCheck.cs` |
| `/health` is mapped with a JSON response writer (status, per-check status/description/`data`), so the endpoint reports loaded state instead of a bare word | `LightFrameObservabilityExtensions.cs` |
| OpenTelemetry registration: `AddSource`/`AddMeter` with the framework wildcard, ASP.NET Core + HTTP client + runtime instrumentation, and the OTLP exporter for traces, metrics and logs | same |
| Framework sources and meters, one per subsystem under `Xpleria.LightFrame.*`: `LightFrameDiagnostics` (Hosting, Logging; Hosting meter with `lf.modules.loaded` / `lf.module.load.duration`), `LightFrameConfigurationDiagnostics` (Configuration, `lf.component-configs.bound`), `LightFrameWebDiagnostics` (Web, `lf.web.pipelines.configured`). Real emission points: module load, the component-config compose pass, the web pipeline, the bootstrap logger factory | `Diagnostics/` in core, `Xpleria.LightFrame.Configuration`, `Xpleria.LightFrame.Web` |
| Log↔trace correlation: `LoggerFactoryOptions.ActivityTrackingOptions` (TraceId, SpanId, ParentId) registered by `AddLogging`, OR-ed so an application that assigns the option itself still wins | `DependencyInjection/DefaultConfiguration.cs` |

### Gate (verified)

- `dotnet build -c Release -t:Rebuild` → **0 errors, 28 warnings**, unchanged in family and count
  from Part A (S1133 16, S2139 32, S4036 8 across both TFM legs; all in `WarningsNotAsErrors`).
- `dotnet test -c Release` → **215/215** on net8.0 and net10.0 (181 prior + 17 new × 2 TFMs).
- `dotnet pack -c Release` → **12** shipping packages + a `.snupkg` each (11 before; the new
  package included, both TFMs, with the framework reference and the six OTel dependencies in the
  nuspec).
- `/health` exercised end to end over a real server (`WebApplication` + `TestServer`): 200, JSON
  body with `"status":"Healthy"`, the check name `application` and the module/plugin counts.
- Negative checks (delete the line, re-run, restore):
  - Removing the `LoggerFactoryOptions` registration fails **exactly** the two correlation tests
    (`AddLogging_EnablesActivityTracking`, `JsonConsoleInsideAnActivity_EmitsTraceIdAndSpanId`).
  - Removing the `services.Configure<OtlpExporterOptions>(...)` registration fails exactly the
    OTLP binding test — which is also what proves the *other* registration (the configure action
    handed to `AddOtlpExporter`) does not carry the binding on its own.
  - Altering the settings-change broadcast's key fails exactly the payload test, so the wire
    contract in B5 below is pinned to the test rather than described.
  - Removing the `lf.modules.loaded` increment fails the load-moment emission test — the emissions
    are asserted, not just the source names.

### Decisions recorded (with the rejected option)

1. **The health check reads modules and plugins from the container**, not from a new framework
   surface. Rejected: adding `LoadedModules`/`LoadedComponents`/`LoadedPlugins` to
   `IApplicationContext` — **those members do not exist there at all** (they are `protected` on
   `BaseApplication`, and per-module typed lists on `BaseModule<,>`; `docs/upgrade/07-Observability.md`
   §7.2.A claims otherwise and has been corrected). Modules and plugins are DI registrations
   (`GetServices<IModule>()` is exactly how `BaseApplication.GetModule<T>` resolves them), so the
   container is the only enumeration surface that exists without an Abstractions contract change —
   and this repo defers breaking Abstractions changes deliberately (see the `Root` shim).
2. **Components are not reported.** `IComponent` has no generic enumeration surface:
   `BaseModule<TComponent>.GetLoadedComponents()` is typed per module and unreachable through
   `IApplicationContext`. A `/health` that claimed to cover components would need that breaking
   addition. Recorded as a limitation below.
3. **`/health` is mapped by the consumer at the pipeline-moment seam**, not auto-mapped inside
   `WebModule`. The P5 seam hands the consumer an `Action<WebApplication>` — and a `WebApplication`
   *is* an `IEndpointRouteBuilder`, so `app.MapLightFrameHealth()` is the whole wiring.
   Rejected: presence-detecting `HealthCheckService` inside `WebModule.ConfigureAppInternal` and
   mapping implicitly. It would put health-check types into the core web package and break the
   first Part B gate ("core + abstractions build without any health-check reference"); it would
   also add an endpoint to an app that never asked for one. The returned
   `IEndpointConventionBuilder` is deliberate: a caller can tag the endpoint the same way the
   framework tags module-owned endpoints.
4. **The Observability package carries `FrameworkReference Microsoft.AspNetCore.App`** and **no**
   `Microsoft.Extensions.Diagnostics.HealthChecks` package reference. `Xpleria.LightFrame.Web.Abstractions`
   already ships a framework reference, so this is the repo's own precedent; and a package
   reference would put the health-check types in two places and fight the pinned
   `Microsoft.Extensions.*` versions of the net8.0 leg (the Scrutor 7.0.0 lesson). Consequence,
   documented in the csproj: this is a web-host package by construction.
5. **The configuration subsystem owns its own diagnostics type** (`LightFrameConfigurationDiagnostics`)
   rather than sharing core's `LightFrameDiagnostics`. `Xpleria.LightFrame.Configuration` references
   **no** other LightFrame package — it is usable standalone — so it cannot see the shared prefix
   constant and spells `Xpleria.LightFrame.Configuration` out. The name is the contract a
   registration matches, so it is pinned by a test.
6. **One `Observability:Otlp` section serves all three signals.** Rejected: per-signal sections —
   no requirement asks for separate collectors, and it is more surface for no behaviour.
7. **`Observability:Otlp:Enabled=false` disables only the exporter**, leaving sources, meters and
   instrumentation registered. Rejected: disabling everything — a test or local run wants the
   instrumentation composed but must not contact a collector, and a consumer can still add its own
   processor. (This was written wrong first and caught before gating; the switch is pinned by a
   test that shows the exported options keep their default endpoint when it is off.)
8. **`ActivityTrackingOptions` is OR-ed with `Configure`, not `PostConfigure`.** Rejected:
   `PostConfigure` — it would re-add tracking over an application that deliberately assigned the
   option itself. `Configure` runs in registration order, so the framework's default is only a
   default.

### Things a reviewer must not take on trust

- **The platform default is `ActivityTrackingOptions.None`.** Measured: with an `Activity` active
  and `IncludeScopes=true`, no TraceId/SpanId appears anywhere until the option is set; the
  framework's `04-Logging.md`/`07-Observability.md` claim that the ids appear "automatically once
  tracing is active" is **false** and the code change here is what makes it true. Both halves are
  required — the option *and* a formatter with `IncludeScopes=true` (Part A's JSON console).
- **`AddOtlpExporter`'s configure action is not observable through `IOptions<OtlpExporterOptions>`.**
  Measured: the action is not invoked at all until the exporter itself is built, and no
  `IConfigureOptions<OtlpExporterOptions>` descriptor exists. The section is therefore bound onto
  the default-name options as well, and that registration is what the test pins. Both apply the
  same values. Do not "simplify" either one away without re-measuring.
- **OpenTelemetry 1.19.1 has no `OtlpExportProtocol` overload** of `AddOtlpExporter`, and the
  instrumentation packages stop at **1.19.0** while the core packages are at 1.19.1. Both numbers
  are in `Directory.Packages.props` deliberately. Their net8.0 dependency groups floor
  `Microsoft.Extensions.*` at 8.0.0/8.0.2, which is why they do not disturb the net8 pins.
- **The assembly scan registers every `IModule`/`IPlugin` in the test assembly.** Test doubles for
  those interfaces must keep their constructor parameters optional (the existing fixtures do) or
  `EnsureScanned()` fails to resolve them and unrelated spine tests break. This cost a debugging
  round; the fakes follow the convention.
- **The "guarded by trimming/AOT annotations" wording in `07-Observability.md` §7.3 is
  aspirational.** There is no reflection in the diagnostics types, so no `RequiresUnreferencedCode`
  is warranted. The real hazard is that a registration matches sources by **name**, which the
  linker cannot see: the extension touches `LightFrameDiagnostics` statically to defeat it, and the
  Configuration/Web packages keep their own sources alive by raising them.
- **No collector is contacted in CI.** The exporter's *sending* is not exercised anywhere; what is
  pinned is the options binding and the disabled switch. Do not read the OTLP gate as "spans
  arrive at a collector".

### Test coverage audit (per Part B source file)

| Source | Tests |
|---|---|
| `LightFrameHealthCheck.cs` | Healthy with counts; Unhealthy with the pending module named; Degraded with the disabled plugin named; pending outranks disabled; empty container is Healthy with zero counts (5) + the `/health` end-to-end test |
| `LightFrameObservabilityExtensions.cs` | OTLP section binds endpoint/protocol/headers/timeout; `Enabled=false` leaves the exporter unconfigured; the check is registered under `application`; `/health` over a real server (4) |
| `LightFrameDiagnostics` / `LightFrameConfigurationDiagnostics` / `LightFrameWebDiagnostics` | the wildcard registration matches all four subsystem sources, including the standalone package's literal name (1) |
| `DefaultConfiguration.AddLogging` (correlation) | the option is set (1); a real JSON console capture inside an `Activity` contains `TraceId` and `SpanId` (1) |
| `LightFrameConsoleLoggingExtensions` | `IncludeScopes`/`UseUtcTimestamp` (1) |
| `SettingsChangeBroadcaster` (B5) | the bridge is registered by `ConfigureWebServices` (1); a changed section is broadcast on the documented method with the settings key and the new values (1); stopping the host stops following the settings (1) |
| Emission points | **two of four asserted**: a real module load step produces the `module.load` span (tags included) plus both hosting instruments, and the component-config compose pass produces `component-configs.compose` plus its counter. Not asserted: `web.pipeline.configure` (needs a hosted `WebModule`) and `logging.bootstrap-factory` (a process-wide `Lazy`, so a test could see another test's initialisation order) — code-reviewed only, recorded rather than skipped silently |

### Files touched by Part B

`src/Xpleria.LightFrame/Diagnostics/LightFrameDiagnostics.cs` (new),
`src/Xpleria.LightFrame.Configuration/Diagnostics/LightFrameConfigurationDiagnostics.cs` (new),
`src/Xpleria.LightFrame.Web/Diagnostics/LightFrameWebDiagnostics.cs` (new),
`src/Xpleria.LightFrame.Observability/` (new package: csproj, `LightFrameHealthCheck.cs`,
`LightFrameObservabilityExtensions.cs`), `src/Xpleria.LightFrame/BaseApplication.cs`,
`src/Xpleria.LightFrame/Logging/LogFactory.cs`, `src/Xpleria.LightFrame/DependencyInjection/DefaultConfiguration.cs`,
`src/Xpleria.LightFrame.Configuration/ComponentConfigBinder.cs`, `src/Xpleria.LightFrame.Web/WebModule`2.cs`,
`src/Xpleria.LightFrame.Web/SignalR/SettingsChangeBroadcaster.cs` (new, B5),
`src/Xpleria.LightFrame.Web/DependencyInjection/DefaultWebConfiguration.cs` (B5),
`Directory.Packages.props`, `Xpleria.LightFrame.slnx`,
`test/Xpleria.LightFrame.Tests/ObservabilityTests.cs` (new),
`test/Xpleria.LightFrame.Tests/SettingsBroadcastTests.cs` (new, B5),
`test/Xpleria.LightFrame.Tests/DiagnosticsEmissionTests.cs` (new),
`test/Xpleria.LightFrame.Tests/Xpleria.LightFrame.Tests.csproj`.

### Deferred — decided to stay open, each with its reason

These are decisions, not omissions. Each has the evidence that says why now is the wrong moment.

1. **`/health` does not report components** (decision 2 above). `IComponent` has no generic
   enumeration surface — `BaseModule<TComponent>.GetLoadedComponents()` is typed per module — so
   covering components needs an addition to the Abstractions contract. The repo defers breaking
   Abstractions changes deliberately (the precedent is the `Root` shim), and no consumer has asked
   for a component-level health signal. Revisit with the next contract revision.
2. **Schema discovery was deferred at the Phase 6 Part B checkpoint and is now implemented.** The
   checkpoint finding was that the legacy schema is a hand-authored per-config embedded resource
   (`JsonConfig.Schema` is populated from `assembly.GetManifestResourceStream(schemaFileName)`,
   `src/Xpleria.LightFrame/Config/JsonConfig.cs:49`), while new settings POCOs had no schema artifact.
   The owner later approved the same hand-authored resource model for the new system. Optional
   `IComponentConfig.SchemaResourceName` metadata feeds `ComponentConfigSchemaCatalog`; missing
   resources are omitted, and invalid JSON Schemas fail fast with component/resource context.
   `SettingsHub.GetSchemaList()` merges component schemas (settings type full name keys) with the
   legacy schema list. Tests cover discovery, omission, invalid content, and the hub merge. Automatic
   generation and broad provider abstractions remain deferred.
3. **The OTLP exporter's sending is not exercised anywhere.** No collector is contacted in CI, so
   the exported *options* and the `Enabled` switch are what is pinned. Closing it means running an
   in-memory OTLP receiver in the suite; that is worth doing when something depends on the wire
   actually leaving the process.
4. **At the Phase 6 Part B checkpoint, the `S2139` findings were still exempted.** `Directory.Build.targets` then labelled S2139 (rethrow with
   context, or log and handle) as logging/observability — 8 sites per TFM leg in
   `CloudHost`, `GenericSelfHostService`, `SelfHost` and the Topshelf `ServiceFactory`. The fix
   changes rethrow semantics (and therefore the exception types consumers catch), a behavioural
   change that was deliberately held for its own decision. **This checkpoint was superseded by
   the contextual-exception follow-up at the end of this document.**
5. **No service resource is configured** by the package (no `ResourceBuilder`/`service.name`), so a
   collector sees the exporter's default resource; `OTEL_SERVICE_NAME` covers the common case. A
   configuration-driven resource is deferred until a collector actually needs to distinguish
   services.
6. **The settings broadcast is fire-and-forget** (recorded inside B5): a failed send is logged and
   a client that has gone away is not retried, and only settings types with a component config and
   an options registration are followed.

Not deferred, for the record: the health check resolves modules and plugins from the root provider
on every call, which is correct for the singleton registrations the scan produces; it would need
revisiting only if a subsystem ever registered a module as scoped.

### B5. `SettingsHub` ↔ `IOptionsMonitor` — **implemented**

The browser follows configuration changes: `SettingsChangeBroadcaster`, a hosted service, subscribes
to the options monitor of every registered component config's settings type and broadcasts each
change to every connected client.

Why the shape is what it is:

- **A hosted service, not a compose-time hook.** P5 deferred this as needing "a post-`Build()`
  seam"; hosted-service startup is exactly that seam, and it is where the settings types (runtime
  types) can be closed over the generic monitor by reflection.
- **`IOptionsMonitor<T>.OnChange` is the signal**, and it is the whole reason this works: measured,
  it fires both on `IConfigurationRoot.Reload()` and on a real JSON-file rewrite with
  `reloadOnChange` — so a write from the settings hub and an external edit both surface. No file
  watcher of our own.
- **The wire contract** (which the future TypeScript project implements; the TS package does not
  exist yet, so this is ours to define): method **`SettingsChanged`**, two arguments — the fully
  qualified name of the settings type (the same key `SettingsHub.GetSchemaList()` uses) and the new
  settings object, serialized by the hub protocol's `System.Text.Json` options (camelCase, named
  enums, ignore-null — the P5 contract). Pinned by a test that asserts the literal method name and
  key.
- **A new method name rather than reusing `SettingsUpdated`.** `SettingsUpdated` already carries the
  *legacy store* on connect (`SettingsHub.OnConnectedAsync`) and on `SelfHostModule`'s enable path;
  the two payloads are different shapes, so overloading one name would be a trap for the client.
- **Registered in `DefaultWebConfiguration.ConfigureWebServices`**, next to `AddSignalR` — the place
  where `IHubContext<SettingsHub>` becomes resolvable. A container that replaces SignalR resolves
  no hub context and the service logs and no-ops instead of failing startup.
- **One settings type that cannot be monitored does not cost the others**: the per-type subscription
  is wrapped, logged and skipped.

Deferred *within* B5, recorded rather than hidden: the broadcast is fire-and-forget (a failed send
is logged, and a client that has gone away is not retried), and only the settings types that have a
component config and an `IOptionsMonitor` registration are followed.

## Follow-up — S2139 contextual exception handling (resolved)

This supersedes the earlier deferred S2139 note (#4 above and the prior `Next` line). The
user clarified the required semantics: do not emit duplicate exception logs; instead throw a
contextual exception containing the relevant input values and the original exception.

`LightFrameHostStartException` now captures an immutable `Context` dictionary, names the host
kind and operation, puts the original failure message in the outer message, and retains the
original exception as `InnerException` (including its stack). Context is deliberately limited to
non-secret values needed to identify the failure:

- Cloud hosting (both entry points): hosting environment and hosting model; the Startup type
  for the generic-host entry point, or callback-presence and cancellation-token capability for
  minimal hosting.
- SelfHost (both entry points): URL, hosting environment, hosting model, custom Kestrel-options
  and configure-host indicators; Startup type on the generic-host path, or cancellation-token
  capability on the minimal-host path. Access-denied failures also carry the URL-ACL next step
  and nested cause in the exception context.
- Development-config loading: configuration file path, settings type, and configuration
  directory.
- Topshelf service startup: service type, service name/display name/description, hosting
  environment, single-instance setting, and process ID.

All eight former log-then-rethrow sites now throw this type without logging the same exception.
`S2139` was removed from `WarningsNotAsErrors`; the rule is consequently enforced by the normal
warnings-as-errors gate. `HostingExceptionTests` exercise Cloud and SelfHost wrapping, verify the
original exception identity and contextual values, and verify the captured context is stable.
The full Release rebuild after removing the exemption has 0 errors and 12 remaining warnings
(S1133 and S4036 only). `dotnet test Xpleria.LightFrame.slnx -c Release` passed **223/223**
across net8.0 and net10.0. `dotnet pack Xpleria.LightFrame.slnx -c Release --no-restore`
completed and produced packages for the packable projects; the example Cloud project is
intentionally non-packable.

## Approved schema-discovery follow-up — implemented

The owner-approved hand-authored schema contract is implemented without coupling the Configuration
package to the legacy store. `IComponentConfig.SchemaResourceName` is optional and resolved against
the config implementation's assembly; `ComponentConfigSchemaCatalog` omits absent resources and
validates each supplied resource with JsonSchema.Net 9.4.1 under its declared dialect (Draft
2020-12 when `$schema` is absent), wrapping failures in an `InvalidOperationException` with
component/resource context. The catalog preserves schema text and keys entries by `SettingsType.FullName`.
`SettingsHub.GetSchemaList()` includes only `UserEditable` component schemas, merges them with
legacy schemas, and lets a new component schema win on an identical key. Automatic schema generation and broader provider abstractions remain deferred.

Verification after this follow-up: `dotnet build Xpleria.LightFrame.slnx --configuration Release
--no-incremental` succeeded with 0 errors and 12 existing warnings; the checked-in CI test command
`dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage` passed
**233/233** tests across net8.0 and net10.0, including five schema-discovery tests.

## Next

- Phase 7 is landed. Remaining release work (publication verification, the pre-1.0 Newtonsoft/core
  boundary, signing assessment, and configuration-format extension-contract review) is listed in
  `agent-docs/Progress-Phase-7.md`.

## Modernization point 3 follow-up — health cancellation and direct telemetry evidence (2026-10-28)

The Part B checkpoint statements above that OTLP sending and the web/bootstrap emission sites were unverified are historical and superseded as follows:

- **A-005:** `LightFrameHealthCheck.CheckHealthAsync` now returns a canceled task immediately for an already-canceled token, before resolving framework services. `HealthCheck_PreCanceledToken_ReturnsCanceledTaskWithoutEnumeration` verifies cancellation and that enumeration is not reached.
- **Direct OTLP trace delivery:** `AddLightFrameObservability_DeliversTraceThroughOtlpHttpProtobuf` uses the real configured exporter and receives its protobuf request on an in-process loopback HTTP listener at `/v1/traces`; it asserts path, content type, nonempty payload, and the emitted span name. A temporary exporter-removal mutation caused the bounded collector test to fail; restored registration passed. This verifies the trace signal only—not metrics/logs delivery or a live external collector. The test supplies the explicit trace HTTP route and makes no multi-signal routing claim.
- **Instrumentation emissions:** production web composition asserts `web.pipeline.configure` plus its counter; `BootstrapLoggerCreation_EmitsTheFactoryActivity` asserts the bootstrap-factory activity in an isolated load context. Removing the counter or activity made its test fail; restored code passed.

The complete Release and Debug solution rebuilds each passed with 0 errors and 8 existing S1133 warning instances. The checked-in MTP suites each passed 299 total, 0 failed/skipped across net8.0/net10.0. No CI run or package publication was used. Component health reporting remains deliberately deferred as documented above.

## Point 4 follow-up — CA1727 rule mapping (2026-10-28)

A-011 is corrected in `docs/upgrade/10-Migration-Guide.md`. The migration guide now separates CA2254 constant-template checks, CA2017 template/argument counts, CA1727 PascalCase named-placeholder casing, and CA1848 `LoggerMessage` guidance. It explicitly states that CA1727 does not flag ordinal placeholders, consistent with `.editorconfig` and `docs/upgrade/04-Logging.md`. Analyzer severities and policy were not changed.
