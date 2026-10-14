# Progress — Phase 6 Part A: Logging

> Status: **Part A implemented and gated; Part B (observability) not started.** Plan:
> `agent-docs/Phase-6-Plan.md`. Spec: `docs/upgrade/04-Logging.md` (Level 4).
> Phase 6 was split into Part A (logging) and Part B (observability); this file covers Part A.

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
| `dotnet build -c Release -t:Rebuild` (whole solution incl. examples, new Serilog project) | **0 errors; 28 warnings** (was 26 at the Part A baseline). All three families are already in `WarningsNotAsErrors`: S2139, **S1133 6→16** (the new `[Obsolete]` on `LightFrameLogging.Configure`), S4036 |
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

## Next

Part B (`Phase-6-Plan.md` §Part B): the `Xpleria.LightFrame.Observability` package,
`LightFrameHealthCheck` + `/health`, framework `ActivitySource`/`Meter`, OTLP export from
configuration, and the `SettingsHub` ↔ `IOptionsMonitor` wiring that overlaps P5's deferred
`SettingsUpdated` item.
