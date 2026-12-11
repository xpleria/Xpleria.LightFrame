# Phase 6 Plan — Logging & observability

> Status: **Part A and Part B implemented and gated.** This is the task breakdown for
> plan Phase 6 (`agent-docs/Phase-Plan.md` §Phase 6). Specs: `docs/upgrade/04-Logging.md`
> (Level 4) and `docs/upgrade/07-Observability.md` (Level 7).
> Both parts' results, verified gates, decisions and open limitations are recorded in
> `agent-docs/Progress-Phase-6.md`.
>
> Plan gate (`Phase-Plan.md`): *structured logs carry `TraceId`/`SpanId`; `/health` reflects
> real framework state; core packages carry zero observability dependencies.*
>
> Phase 6 is split into two parts. **Part A (Logging)** is the Level 4 body and depends on
> nothing outside the P2 spine and the P4 configuration system, both landed. **Part B
> (Observability)** is Level 7, opt-in and additive, and depends on Part A for the structured
> output and on P5 for the pipeline it maps `/health` into.

## Verified starting state (measured 2026-10-14, branch `feature/modernization`)

| Fact | Evidence |
|---|---|
| `AddFilter("*", LogLevel.Trace)` is the live default | `src/Xpleria.LightFrame/DependencyInjection/DefaultConfiguration.cs:62` |
| The bootstrap factory also opens everything | `src/Xpleria.LightFrame/Logging/LogFactory.cs:41` (`SetMinimumLevel(LogLevel.Trace)`) |
| `LightFrameLogging.Configure` is static mutable state, set before service building | `src/Xpleria.LightFrame/Logging/LightFrameLogging.cs:25` |
| `LogFactory` is `Lazy<ILoggerFactory>`-backed, no DI source | `src/Xpleria.LightFrame/Logging/LogFactory.cs:17,23` |
| No `CA2254`/`CA2017`/`CA1727`/`CA1848` severity is set in `.editorconfig` | grep of `.editorconfig` (225 lines) returns nothing |
| No `OpenTelemetry` or `HealthChecks` reference exists anywhere in the tree | grep over `src/`, `test/`, `examples/` returns nothing |
| `appsettings.json` is loaded optionally from `AppContext.BaseDirectory`, env prefix `LightFrame_` | `DefaultConfiguration.cs:111-114` |
| No `appsettings.json` exists in the repo | `find -name 'appsettings*.json'` (excluding bin/obj) returns nothing |
| The pre-`Build()` host hook exists and is the platform-integration point | `GenericService`1.cs:207` (`ConfigureHost(IHostApplicationBuilder)`) |
| Baseline gate before Phase 6 | `dotnet build -c Release -t:Rebuild` → 0 errors, 26 warnings/TFM; `dotnet test -c Release` → 163/163 |

## Part A — Logging (`04-Logging.md`) — **implemented and gated** (`Progress-Phase-6.md`)

### A1. Drive level filters from configuration; drop the Trace-everything default
- Remove `logging.AddFilter("*", LogLevel.Trace)` from `DefaultConfiguration.AddLogging`.
- Add an overload `AddLogging(IServiceCollection, IConfiguration)` that calls
  `logging.AddConfiguration(configuration.GetSection("Logging"))` so category levels come from
  the `Logging` section (env/appsettings), with `reloadOnChange` inherited from the config chain.
  Keep the parameterless overload working for callers with no configuration.
- Tone the bootstrap factory (`LogFactory.CreateFactory`) off `LogLevel.Trace` to the logging
  default, still overridable by the provider hook.
- **Gate:** with no `Logging` section, Information-and-above still prints; adding a
  `Logging:LogLevel:<Category>` key changes that category's level; no `Trace`-everything default
  remains in either path.
- **Outcome:** the overload landed. Measured correction: the host builder already registers
  `AddConfiguration(Configuration.GetSection("Logging"))` itself, so the framework needs **no**
  new registration line — the change that delivers config-driven levels is the removal of the
  Trace filter that overrode those rules (a spine-level `AddConfiguration` was written, measured
  as redundant, and removed). Pinned end-to-end by
  `GenericServiceSpineTests.StartAsync_LoggingSection_DrivesTheHostsLoggerFactory`.

### A2. Move provider wiring to the host; retire the static hook
- The compose moment already configures the host's logging (`services.AddLogging` and
  `builder.Logging` are the same `IServiceCollection`-backed set on `HostApplicationBuilder`);
  document `ConfigureHost(IHostApplicationBuilder)` as the host-level provider point.
- Mark `LightFrameLogging.Configure` `[Obsolete]` with guidance to configure
  `builder.Logging` in `ConfigureHost`; keep it functional so existing consumers keep building.
- **Gate:** a consumer can add a provider from `ConfigureHost`; the obsolete marker is the only
  change to the hook's behaviour; no build break in `Xpleria.LightFrame.NLog` or examples.

### A3. Source `LogFactory` from DI
- Add `GetLogger<T>(IServiceProvider)` / `GetLogger(string, IServiceProvider)` overloads that
  resolve `ILoggerFactory` from the provider and fall back to the bootstrap factory.
- Keep the static `Instance`/`GetLogger<T>()` as the bootstrap path (it legitimately runs before
  the provider exists).
- **Gate:** a logger resolved with a provider uses that provider's factory; the static path is
  unchanged when no provider is supplied.

### A4. Logging analyzers enabled and clean
- Set `CA2254` (constant template) and `CA2017` (parameter count) to `warning` in
  `.editorconfig` — measured 0 findings each, so both are clean. Enable `CA1727` and `CA1848`
  too (see the resolution below), and fix any `CA2254`/`CA2017` findings (none exist).
- `CA1848` (prefer `LoggerMessage`): **resolved — left as `suggestion`.** Measured at `warning`:
  CA1848 reports 976 lines (≈488 per TFM leg), CA1727 ("Use PascalCase for named placeholders",
  *not* the ordinal rule this spec describes) reports 760 (≈380 per leg). Promoting either is a
  repo-wide refactor that fails the Release gate; the counts are recorded in `.editorconfig`.
- No `Microsoft.Extensions.Logging.Analyzers` package is added — it does not exist; the rules
  ship in the already-referenced `Microsoft.CodeAnalysis.NetAnalyzers`.
- **Gate:** Release build clean with the enabled rules; zero ordinal/non-constant-template
  findings; no non-existent analyzer package referenced.

### A5. Structured-output baseline
- Audit every log template for ordinal placeholders and non-constant templates; fix.
- Add an opt-in JSON console formatter helper
  (`ConsoleFormatterNames.Json` via `UseConsole`/`AddConsole`), leaving the single-line console
  as the default.
- Emit `TraceId`/`SpanId` once Part B activates tracing (no code change here; the property is
  that the structured sink carries them).
- **Gate:** JSON console output carries named properties; default console output is unchanged.

### A6. `Xpleria.LightFrame.Logging.Serilog` extension package
- New project `src/Xpleria.LightFrame.Logging.Serilog` with `AddLightFrameSerilog` on
  `ILoggingBuilder`, mirroring `AddLightFrameNLog`.
- CPM entries for `Serilog`, `Serilog.Extensions.Hosting`, `Serilog.Settings.Configuration`.
- Keep the existing package name **`Xpleria.LightFrame.NLog`** — do not rename to the
  `...Logging.NLog` form the older docs invented.
- Add the project to `Xpleria.LightFrame.slnx`.
- **Gate:** the package builds on both TFMs and packs; `AddLightFrameSerilog` wires Serilog from
  configuration; `dotnet pack` still emits one package + `.snupkg` per shipping project.

## Part B — Observability (`07-Observability.md`, all opt-in) — **implemented and gated**

### B1. `Xpleria.LightFrame.Observability` extension package
OpenTelemetry (`OpenTelemetry`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`,
`OpenTelemetry.Extensions.Hosting`) + `Microsoft.Extensions.Diagnostics.HealthChecks`. Core and
Abstractions untouched.

### B2. `LightFrameHealthCheck` + `/health` — **implemented; mechanism corrected**
A `IHealthCheck` reporting loaded module/plugin state as Healthy/Degraded/Unhealthy, mapped to
`/health` at the P5 pipeline-moment seam.
- **Correction (measured):** `IApplicationContext` does **not** expose `LoadedModules`,
  `LoadedComponents` or `LoadedPlugins`; those are `protected`/per-module-typed members. Modules
  and plugins are read from `IApplicationContext.ServiceProvider` (`GetServices<IModule>()` /
  `GetServices<IPlugin>()` — how `BaseApplication.GetModule<T>` already resolves them). Components
  have no generic surface and are not reported.
- The `/health` mapping is the consumer's, via `MapLightFrameHealth()` on the `WebApplication` the
  seam hands them; core `Web` stays free of health-check types (see the progress doc's decision 3).

### B3. Framework `ActivitySource`/`Meter` — **implemented; annotation wording corrected**
One source per subsystem (hosting, config, web, logging), named `Xpleria.LightFrame.*`, raised by
the package that owns each subsystem, plus meters for hosting/configuration/web.
- **Correction:** there is no reflection, so no trimming annotation is warranted. The real hazard
  is that registrations match sources by **name**; the extension keeps the core sources alive with
  static references, and the Configuration/Web packages keep theirs alive by raising them.

### B4. OTLP export from configuration — **implemented; A5's "no code change" corrected**
Endpoint, protocol (gRPC/HTTP), headers and timeout from the `Observability:Otlp` section, with
`Observability:Otlp:Enabled=false` registering everything except the exporter.
- **Correction to A5:** the correlation clause did need code. `LoggerFactoryOptions.ActivityTrackingOptions`
  defaults to `None`, so with an active `Activity` no `TraceId`/`SpanId` reaches any sink until it
  is set — and the sink also needs `IncludeScopes=true` (Part A's JSON console has it). Both halves
  are now set and measured end to end.

### B5. Hubs as a monitoring surface — **implemented**
`SettingsChangeBroadcaster` (a hosted service, registered by `DefaultWebConfiguration.ConfigureWebServices`
beside `AddSignalR`) subscribes to the options monitor of every registered `IComponentConfig.SettingsType`
— closing `IOptionsMonitor<TSettings>` over each runtime type by reflection, which is why it needs
the post-`Build()` seam P5 identified — and broadcasts each change through `IHubContext<SettingsHub>`.
`IOptionsMonitor<T>.OnChange` is the signal (measured: it fires on a configuration reload and on a
real file rewrite, so both a settings-hub write and an external edit surface).
**Wire contract** (for the TypeScript project, which does not exist yet): method `SettingsChanged`,
arguments (settings-type full name, new settings object), serialized with the P5 hub JSON contract.
`SettingsUpdated` is deliberately **not** reused — it carries the legacy store on connect.

## Part B gates — all verified except the last, whose scope is narrowed
- Core + Abstractions build without any OTel/health-check reference. **Verified** — the observability
  package is the only one with them, and the `/health` mapping lives there.
- `/health` reports real loaded state. **Verified** — statuses and data pinned per state, and the
  endpoint exercised over a real server (200, JSON, `"status":"Healthy"`, check name, counts).
- `.AddOpenTelemetry()` compiles with sources `Xpleria.LightFrame.*`. **Verified** — the wildcard
  matches all four subsystem sources, including the standalone configuration package's literal name.
- Structured JSON logs contain `TraceId`/`SpanId` when tracing is active. **Verified** — a real
  JSON-console capture inside an `Activity` contains both.
- OTLP exporter sends spans/metrics/logs to a configured endpoint. **Narrowed, not proven:** no
  collector is contacted in CI, so the exported *options* are asserted and the exporter's sending
  is not. Treating this as met would be taking it on trust.

## Sequencing notes
- Part A items A1–A3 touch the compose path; land and gate them before A4's analyzer promotion so
  a template finding is not confused with a wiring regression.
- A6 is the only Part A item that adds dependencies and a project; it is independent of A1–A5 and
  can land last.
- `net8.0` remains a temporary compat TFM through Phase 6; every new package must build on both.
