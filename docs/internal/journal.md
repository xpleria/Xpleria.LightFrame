# Project Journal

This journal captures the current state of the architecture, design strengths, weaknesses, and areas for future improvement. It is meant to evolve alongside the project.

---

## Architecture Overview

The system is built around a host–module–plugin model:

- **Application → Modules → Plugins**, all implementing a shared `IComponent` contract (`Name`, `Icon`, `Config`, `Init()`).
- Each module owns its own nested `IServiceProvider`, built from the plugins loaded into that module.
- Configuration is split into **developer config** and **user settings**, both JSON-backed and hot‑reloadable via change events.
- Multiple hosting modes are supported: console, ASP.NET Core self-host, Windows service (Topshelf), and cloud hosting.
- SignalR hubs provide real-time logs, notifications, and settings updates to a UI.
- A parallel TypeScript package mirrors parts of the architecture (event emitter, hub client, stores).

Overall, the design resembles a lightweight OSGi-style modular host with consistent vocabulary across hosting environments.

---

## What’s Working Well

### Per-module DI isolation
Each module receives its own `IServiceProvider`, preventing cross-module registration collisions. This is a deliberate and valuable design choice that many plugin frameworks skip.

### Clear separation of dev config vs. user settings
Developer/admin-tuned settings and end-user settings are treated as distinct concepts, each with its own JSON store, schema list, and change events.

### Uniform hosting model
Console, web, self-host, and cloud modules all extend the same base module type. Switching hosting modes does not require learning a different plugin model.

### Built-in observability
Notifications, logs, and settings updates are pushed through SignalR hubs, providing a ready-made foundation for admin dashboards.

### Introspectable module/plugin state
`LoadedModules`, `FailedModules`, and `ConflictedModules` (and plugin equivalents) provide structured runtime state that can be surfaced in diagnostics or health endpoints.

---

## Issues and Pain Points

### Heavy dependency footprint
The framework currently pulls in a fairly large set of dependencies: Newtonsoft.Json, SignalR and Mono.Options.

### Fragile config identity
Config keys derived from `AssemblyQualifiedName` are vulnerable to type renames or assembly version changes.  
This needs a real migration/versioning strategy.

### Inconsistent error handling
Some exceptions are logged and swallowed, others logged and rethrown, with no clear policy.  
This makes it difficult to reason about application safety after failures.

---

## Potential Improvements

### Async lifecycle support
Introduce `InitAsync()`, `EnableAsync()`, and `DisableAsync()` to support modules that perform I/O or remote calls during startup.

### Health/status module
Use the existing module/plugin state tracking to expose a JSON or SignalR-based health endpoint.

### Hot-swap plugin loading
Leverage `AssemblyLoadContext` to load/unload plugins without restarting the application.

### Plugin manifests
Add manifest files declaring plugin dependencies, version ranges, and compatibility with the host framework.

### Minimal API support
Allow web plugins to register Minimal API endpoints instead of requiring MVC controllers.

### Config schema versioning
Implement versioned schemas and migrations to avoid orphaned user settings when types or assemblies change.

### Architecture documentation
Create a top-level architecture overview with diagrams explaining:
- Application → Module → Plugin hierarchy  
- Hosting modes  
- Config system  
- SignalR hubs  
- TypeScript package relationship  

This will make onboarding significantly easier.

---

## Open Questions

- How should config versioning and migration be implemented?
- What is the long-term plan for plugin compatibility and versioning?

---

## Next Steps

- Add async lifecycle hooks.
- Fix initialization and namespace bugs.
- Introduce a config versioning strategy.
- Draft the architecture overview document.

---

## Completed Tasks

- [x] Removed the necessity for Topshelf dependency for console & self-host applications. This does not implement windows service support, but it does allow the framework to run in console mode without requiring Topshelf.
- [x] Moved NLog dependencies to optional NuGet packages, allowing users to choose their preferred logging framework.
- [x] Removed AutoMapper dependency.
- [ ] Refactor `Constants` to eliminate global static state and improve testability — **not done yet**:
  `Constants` is still a `static class` backed by `ConstantsConfig` with first-call-wins
  `Initialize`. Tracked in the upgrade plan (Level 3, Phase 3: mark `[Obsolete]`, move layout to the
  `Configuration` package). Fix this claim in the journal, not the plan.
- [x] Added async lifecycle hooks (`InitAsync`, `EnableAsync`, `DisableAsync`, `RunAsync`, etc.).
- [x] Fixed two bugs in `DependencyInjection/DefaultConfiguration.cs` found while reviewing the upgrade
  plan: the `Dependencies` folder exclusion compared a **full path** to a folder name (so it never
  excluded anything) — now compares the leaf name; and an early `return` in the `Modules` branch
  skipped the per-module `ScanRegistrations<IModule>` pass entirely.
- [x] **Scanner regression tests now exist** (Phase 0 item 0), via the `IAssemblySource` seam:
  `ModuleScannerTests` asserts the set of paths the scan offers to the assembly source. Both bugs
  were demonstrated failing against reverted logic. `ConstantsTests` moved into the shared
  `ConstantsCollection` because both classes mutate the static `Constants`.
- [ ] `ScanRegistrations` still swallows failures: a bare `catch { /* ignore bad assemblies */ }` per
  DLL, plus a single `GetTypes()` call that drops *every* valid type on `ReflectionTypeLoadException`.
  Logging is required in the Level 2 rewrite (2.2.A / 2.3 step 3); the base-directory scan also still
  reflects over every `*.dll` in `AppContext.BaseDirectory` (2.1.1 #3–#4).
- [x] Test-infra defects resolved by Phase 0: the `test/Directory.build.props` →
  `build/common.test.props` shim chain (lowercase `b`, Windows-only resolution) is gone, replaced
  by `test/Directory.Build.props` importing the root props; the `IsTestProject` condition that
  only matched `*.UnitTest` is gone with it. The stale `bitbucket-pipelines.yml` is the last
  remaining item — see the Phase 0 entry below.
- [x] **Phase 0 (build + test harness) — done.** CPM via root `Directory.Packages.props`;
  `net8.0;net10.0` for libraries, `net10.0` for tests; `global.json` pins SDK 10.0.400 and
  selects the Microsoft.Testing.Platform `dotnet test` runner; `build/` and the `src`/`test`
  `Directory.build.*` shims deleted; StyleCop beta replaced by Meziantou/Rosynator/Sonar.
  Release builds clean with warnings-as-errors for `src`+`test`; `dotnet test` is 8/8 green.
  - **Four corrections to the plan, all verified against the live feed / SDK:**
    1. `Newtonsoft.Json 13.0.1` (Level 0 baseline) is too low — `AspNetCore.SignalR.Protocols.
       NewtonsoftJson` requires >= 13.0.3. Pinned 13.0.3.
    2. `SonarAnalyzer.CSharp 10.35.0` does not exist; the published build is `10.35.0.4138`.
    3. `Microsoft.Testing.Extensions.CodeCoverage 18.10.1` does not exist; pinned 18.11.0.
    4. xunit.v3 4.0.1 resolves to `xunit.v3.mtp-v2` (Microsoft.Testing.Platform), which is
       **mutually exclusive with VSTest on the .NET 10 SDK**. So `Microsoft.NET.Test.Sdk`,
       `xunit.runner.visualstudio` and the `coverlet.*` collectors are all dropped: the test
       project is `OutputType=Exe` with `xunit.v3` + the MTP coverage extension only. Running
       `dotnet test` **without** `--nologo` — that flag is VSTest-only and is forwarded to the
       test app, which exits 5 and is misreported as "Zero tests ran" (dotnet/sdk#55309).
  - The new analyzers reported **~556 pre-existing findings** at the Phase 0 baseline. Fixing them
    is a refactor outside the no-behavior-change phase. `Directory.Build.targets` now leaves seven
    correctness/security-adjacent rules visible via `WarningsNotAsErrors` (`MA0009`, `MA0134`,
    `S1699`, `S2139`, `S3881`, `S4036`, `S6444`): Release prints warnings but keeps its gate.
    The remaining 37 style rules are in `NoWarn` and do not print; their explicit IDs are the
    inventory. Exit: Phase 2 for MA0134/S1699/S3881 (hosting/DI/lifetimes), Phase 3 for
    MA0009/S6444 (configuration/input), Phase 4 for S2139 (logging), Phase 5 for S4036
    (web/process launching) and the suppressed style rules. Remove exemptions when each group is fixed.
  - `bitbucket-pipelines.yml` replaced. The old one could not run at all: `dotnet/core/sdk:3.1`
    cannot parse `.slnx` or build `net8.0;net10.0`, and the lint step called
    `jb inspectcode HelloProject.sln` on a solution that does not exist. It now builds and tests
    the whole solution (examples included, so a broken example fails the build) on the SDK 10
    image, and packaging is an explicit `dotnet pack` step on tags instead of a build side effect.
    The ReSharper lint step is dropped rather than repaired — the analyzers now run in-build, so
    a separate inspector duplicates them.
  - Examples are `IsPackable=false`: `dotnet pack` on the solution was otherwise emitting
    `Xpleria.ExampleApp.1.0.0.nupkg` and friends. `dotnet pack` now produces exactly the 9
    shipping packages plus a `.snupkg` for each.
  - Examples are deliberately outside the root `Directory.Build.props` (own `net8.0`, no
    analyzers, no warnings-as-errors) but deliberately **inside** CPM: with CPM off, NuGet
    resolves the lowest satisfying transitive and drags in Newtonsoft 3.5.8 / TopShelf 2.1.0.85
    / log4net 1.2.10, failing restore. `CentralPackageTransitivePinningEnabled` is left **off**
    for the same reason. The plan's `examples/Directory.Build.props` opt-out is therefore
    `Directory.Build.props` only, with no `Directory.Packages.props` shadow.
- [x] **Phase 6 Part A (logging) — done** (2026-10-14). Result, verified gates and open
  limitations: `agent-docs/Progress-Phase-6.md`. The `AddFilter("*", LogLevel.Trace)` default is
  gone; levels come from the configuration `Logging` section — the host builder already registers
  `AddConfiguration(...GetSection("Logging"))`, so the fix was removing the filter that overrode
  it, and a spine test pins the end-to-end behaviour. `LightFrameLogging.Configure` is `[Obsolete]`
  in favour of host configuration; `LogFactory` gained DI-sourced overloads;
  `AddLightFrameJsonConsole()` is the structured-output opt-in; the new
  `Xpleria.LightFrame.Logging.Serilog` package ships `AddLightFrameSerilog`.
  - CA2254/CA2017 enabled at `warning` with **0 findings**. CA1727/CA1848 are enabled but left
    `suggestion` — measured ~380 and ~488 findings per TFM leg, i.e. a repo-wide refactor (a
    placeholder rename, a `LoggerMessage` rewrite), not this phase's change.
  - **S2139 was still open at the Part A checkpoint** (the contextual exception follow-up is now recorded in `agent-docs/Progress-Phase-6.md`; it is resolved and removed from the build exemption).
- [x] **Phase 6 Part B (observability) — done** (2026-10-14). Result, verified gates and open
  limitations: `agent-docs/Progress-Phase-6.md`. New shipping package
  `Xpleria.LightFrame.Observability`: `AddLightFrameObservability` + `MapLightFrameHealth` and a
  `LightFrameHealthCheck` that reports the framework's own state (modules/plugins from the
  container; unhealthy on a module that has not loaded, degraded on a disabled plugin). `/health`
  returns JSON and is mapped by the consumer at the P5 seam, so core Web stays free of
  health-check types. Framework sources/meters now exist per subsystem
  (`Xpleria.LightFrame.*`) with real emission points, and OTLP endpoint/protocol/headers come from
  the `Observability` configuration section.
  - **Corrected twice-measured claim:** `ActivityTrackingOptions` defaults to `None`, so
    `TraceId`/`SpanId` do *not* reach logs "automatically once tracing is active" — a code change
    was needed, and the sink also needs `IncludeScopes=true`. Pinned by a real console capture.
  - `SettingsHub` ↔ `IOptionsMonitor` closed here: `SettingsChangeBroadcaster` (a hosted service,
    composed beside `AddSignalR`) follows every component config's settings type through
    `IOptionsMonitor.OnChange` and broadcasts a change to all clients on `SettingsChanged` with the
    settings key and the new values. The TS package does not exist yet, so the shape is defined here
    and pinned by a test; `SettingsUpdated` is left alone because it carries the legacy store.
  - Deferred with their reasons, in the progress doc: components in `/health` (needs an Abstractions
    contract change), the OTLP exporter's sending (no collector in CI), the `S2139` exemption exit
    (resolved in the follow-up recorded in `agent-docs/Progress-Phase-6.md`), and a config-driven
    service resource. Schema discovery was deferred at the checkpoint and is now implemented, as
    recorded in `agent-docs/Progress-Phase-6.md`.
- [x] **Phase 7 (packaging, versioning, publishing) — done** (2026-10-15). Result, verified gates,
  decisions and the open items: `agent-docs/Progress-Phase-7.md`. Versions now come from git
  (`GitVersion.yml` + `GitVersion.MsBuild`; the hand-edited `<Version>0.1.0</Version>` is gone from
  all twelve csproj), SourceLink embeds the Bitbucket source mapping, `ContinuousIntegrationBuild`
  and `EmbedUntrackedSources` only bite in CI, `Microsoft.CodeAnalysis.NetAnalyzers` no longer ships
  as a dependency of every package, and the pipeline packs on `release/*` and publishes on a tag
  using a secured `NUGET_API_KEY` (failing loudly when it is unset). Renovate replaces Dependabot,
  which does not exist outside GitHub.
  - **Publishing is deferred by decision** until release checks and verification are complete,
    and is off by an explicit switch (`PUBLISH_ENABLED`): a tag packs and stops today. No version
    has ever been published. Package signing is deferred pending distribution requirements; YAML
    remains unsupported, with `ConfigFileFormat` kept as a future extension point and its contract
    to be revisited before 1.0; Newtonsoft extraction is a pre-1.0 boundary decision. The required
    core-boundary inventory is complete; the owner choice remains open (see
    `agent-docs/Newtonsoft-Core-Boundary-Inventory.md`). Future configuration migrations are component-owned, with version metadata deferred until a real
    settings-shape change. Owner decisions, including the net8.0 support policy, are recorded in
    `agent-docs/Owner-Decisions-2026-10-19.md` and its resolution addendum.
- [ ] Upgrade plan (`docs/upgrade/`, Levels 0–10) — **all seven plan phases are landed** (P0–P7).
  Remaining: first publication after verification; pre-1.0 Newtonsoft/core boundary (inventory complete; owner choice open) and configuration-format extension-contract review. Approved hand-authored schema discovery is implemented; see `agent-docs/Progress-Phase-6.md`. `net8.0` remains for now and is to be
  reviewed before the first stable release; end of support is not an automatic removal date. Phase
  details: `agent-docs/Progress-Phase-4.md`, `agent-docs/Progress-Phase-6.md`, and
  `agent-docs/Progress-Phase-7.md`.