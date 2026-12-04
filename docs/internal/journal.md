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

## Analyzer-warning cleanup follow-up (2026-10-27)

The analyzer inventory in the earlier Phase 0/2 notes is historical; warning cleanup through group77 is complete on `feature/modernization`, with all groups independently reviewed. Group57 review covered only the two S6678 template changes; a separate constructor-accessibility hunk in the cumulative staged file is outside group57. Structured-property key casing impacts are recorded for groups60–77. Four S1133 warnings remain on intentional next-major deprecations. Owner decision (2026-10-27): defer removal because internal projects may depend on these APIs; retain the APIs, existing deprecation markers, and visible warnings. The `cmdLineDict` ordinal comparer is a prior group45 change, already reviewed in that group. No packages have been published.

- Group 51 documents the 12 intentional empty S108 blocks (best-effort cleanup/catch paths and deliberately started/disposed Activity scopes); the cleared scan reports S108=0.
- Group 52 removes all seven MA0056 findings: constructor/resource initialization now bypasses overridable setters while retaining the public virtual properties, and `SelfHostApplication.ConfigureSettings` runs once from `ConfigureApp` after derived construction. Derived setter overrides no longer intercept base-constructor/resource initialization; record this behavior change in pre-stable release materials. The constructor-dispatch regression tests passed 12/12 across net8.0/net10.0.
- Group 53 removes four S2326 findings by renaming the core and Topshelf application convenience methods to `RunApplication<TApplication>` / `RunApplicationAsync<TApplication>`; the unused `TApplicationDevConfig` parameter is gone. Reflection tests now pin the API shape in both factories, and the test project references Topshelf for the second check. This is a pre-stable source-compatibility change; no packages have been published.
- The first group53 review passed and suggested Topshelf reflection coverage. The test was verified red against temporary old Topshelf signatures (`Assert.Single` found no `RunApplication` method), then green; the temporary production edit was restored. The focused API suite passed 4/4 across both TFMs.
- Group 54 fixes two suppressed S6678 placeholders in `LegacyConfigMigrator` (`key`→`Key`, `relativePath`→`RelativePath`, `section`→`Section`). Rendered text is unchanged; structured property keys change, with no in-repo tests/docs referencing the prior keys. The S6678 exemption remains pending the other findings; the scoped review passed.
- Group 55 fixes two suppressed S6678 placeholders in `CloudApplication` (`module`→`Module`, `loadedModule`→`LoadedModule`) and updates the developer and agent best-practices examples to PascalCase. Rendered text is unchanged; structured property keys change. The scoped independent review passed.
- Group 56 resolves three suppressed S6678 findings in SelfHost logs: `{assembly}`→`{Assembly}`, `{webRootNamespace}`→`{WebRootNamespace}`, `{module}`→`{Module}`, and `{url}`→`{Url}`. Rendered messages are unchanged; structured property keys change case. The cleared scan has no S6678 in the two changed source files. The scoped independent review passed.
- Group 57 resolves two suppressed S6678 findings in `ConsoleComponent` by changing `{name}` to `{Name}` in two log templates; rendered messages are unchanged and the structured property key changes case. No in-repo tests reference those messages. The scoped independent review passed; the separate constructor-accessibility hunk is outside group57.
- Group 58 resolves two suppressed S6678 findings in `SettingsHub` by changing `{userSettingsFullyQualifiedName}` to `{UserSettingsFullyQualifiedName}` and `{error}` to `{Error}`. Rendered messages are unchanged; structured property keys change case. No in-repo tests reference these messages. The scoped independent review passed.
- Group 59 resolves two suppressed S6678 findings in `WebApplication`: `{moduleFullName}`→`{ModuleFullName}`, `{conflictingModuleFullName}`→`{ConflictingModuleFullName}`, and `{message}`→`{Message}`. Rendered messages are unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `WebApplication.cs`; downstream structured-log consumers expecting the old lowercase property keys may need adjustment. The scoped independent review passed.
- Group 60 resolves two suppressed S6678 findings in `BaseModule` by changing `{name}`→`{Name}` and `{module}`→`{Module}`. Rendered messages are unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `BaseModule.cs`; downstream consumers matching structured keys case-sensitively may need adjustment. The scoped independent review passed.
- Group 61 resolves six suppressed S6678 findings in `LogHub`: all six severity-specific methods changed `{message}` to `{Message}`. Rendered messages are unchanged; the structured property key casing changes, which may require downstream case-sensitive consumers to adjust. The cleared scan has no S6678 remaining in `LogHub.cs`. The scoped independent review passed; case-sensitive downstream consumers may need to adjust to the `Message` key.
- Group 62 resolves two suppressed S6678 findings in `WebModule<TComponent,TPlugin>`: `{module}`→`{Module}`, `{pluginFullName}`→`{PluginFullName}`, and `{conflictingPluginFullName}`→`{ConflictingPluginFullName}`. Rendered text is unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `WebModule`2.cs`. Downstream case-sensitive consumers may need to update property-key matches. The scoped independent review passed.
- Group 63 resolves two suppressed S6678 findings in `ConstantsInitializer` by changing `{file}`→`{File}` and `{message}`→`{Message}`. Rendered text is unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `ConstantsInitializer.cs`. The scoped independent review passed; downstream case-sensitive structured-log consumers may need to account for the renamed keys.
- Group 64 resolves two suppressed S6678 findings in `InstanceLock` by changing `{instance}`→`{Instance}`, `{lockPath}`→`{LockPath}`, and `{message}`→`{Message}`. Rendered messages are unchanged; structured property keys change case, so downstream case-sensitive consumers may need adjustment. No test source references these log messages. The cleared scan has no S6678 remaining in `InstanceLock.cs`. The scoped independent review passed; downstream case-sensitive consumers may need to adjust to the renamed keys.
- Group 65 resolves four suppressed S6678 findings in `ConsolePlugin`: `{plugin}`→`{Plugin}` in enable/disable failure logs and `{name}`→`{Name}` in initialization logs. Rendered messages are unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `ConsolePlugin.cs`. The scoped independent review passed; the structured-property key casing impact is recorded.
- Group 66 resolves three suppressed S6678 findings in `DefaultConfiguration`: `{message}`→`{Message}`, `{assembly}`→`{Assembly}`, and `{type}`→`{Type}` in argument parsing, assembly scanning, and component-config logs. Rendered messages are unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `DefaultConfiguration.cs`. Group66's scoped independent review passed; the `cmdLineDict` comparer hunk is an earlier group45 change, not part of group66.
- Group 67 resolves seven suppressed S6678 findings in `GenericService<TApplication>`: six `{message}`→`{Message}` and one `{minWorker}`→`{MinWorker}`. Rendered text is unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `GenericService`1.cs`. The scoped independent review passed; the structured-property casing impact is documented.
- Group 68 resolves five suppressed S6678 findings in the first half of `BaseModule<TComponent>` logging: `{name}`→`{Name}`, `{message}`→`{Message}`, `{count}`→`{Count}`. Rendered messages are unchanged; structured property keys change case. Five later S6678 findings remain in `BaseModule`1.cs` for a subsequent group. The scoped group68 review passed; downstream case-sensitive consumers may need to update property-key matches.
- Group 69 resolves the five remaining suppressed S6678 findings in `BaseModule<TComponent>`: `{name}`→`{Name}` and `{message}`→`{Message}` in setup/service-provider errors and trace logs. Rendered messages are unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `BaseModule`1.cs`. The scoped independent review passed; downstream case-sensitive consumers may need to adjust property-key matches.
- Group 70 resolves five suppressed S6678 findings in the first half of `BaseModule<TComponent,TPlugin>` logging: `{plugin}`→`{Plugin}`, `{name}`→`{Name}`, `{message}`→`{Message}`. Rendered text is unchanged; structured property keys change case. Six later S6678 findings remain in `BaseModule`2.cs` for the next group. Group70's scoped independent review passed; downstream consumers using case-sensitive property-key matches may need adjustment.
- Group 71 resolves the six remaining suppressed S6678 findings in `BaseModule<TComponent,TPlugin>`: `{name}`→`{Name}` and `{message}`→`{Message}` in plugin initialization, setup, loading, and service-provider logs. Rendered messages and arguments are unchanged; structured property keys change case. The cleared scan has no S6678 remaining in `BaseModule`2.cs`. The scoped independent review passed; downstream consumers using case-sensitive structured keys may need adjustment.
- Group 72 resolves five suppressed S6678 findings in `BaseApplication.cs`: `{message}`→`{Message}` in the component-schema error log and four `NotifyAsync` branches. Rendered text is unchanged; the structured property key changes case. Eighteen other S6678 findings remain in the file.
- Group 73 resolves six suppressed S6678 findings in `BaseApplication.UpdateConfigFileAsync`: `{fileName}`→`{FileName}` in config-file update/access/path/serialization logs. Rendered text is unchanged; the structured property key changes case. Twelve other S6678 findings remain in `BaseApplication.cs`. The scoped review passed; downstream case-sensitive consumers may need to update structured property matches.
- Group 74 resolves three suppressed S6678 findings in `BaseApplication.InitModulesAsync`: `{module}`→`{Module}` and `{message}`→`{Message}`. Rendered messages and arguments are unchanged; structured property keys change case. Nine other S6678 findings remain in `BaseApplication.cs`. Scoped review passed; case-sensitive log queries may need adjustment.
- Group 75 resolves three suppressed S6678 findings in BaseApplication scan/startup logs: `{count}`→`{Count}` and `{instance}`→`{Instance}`. Rendered text and arguments are unchanged; structured property keys change case. Six other S6678 findings remain in `BaseApplication.cs`. The scoped review passed; case-sensitive consumers may need to update structured-property matches.
- Group 76 resolves two suppressed S6678 findings in `BaseApplication.ReadConfigStoreAsync`: `{fileName}`→`{FileName}` for missing/empty config-file trace logs. Rendered messages and arguments are unchanged; the structured property key changes case. Four other S6678 findings remain in `BaseApplication.cs`. Scoped review passed; downstream case-sensitive consumers may need to adjust property-key matches.
- Group 77 resolves the four remaining suppressed S6678 findings in `BaseApplication.cs`: module shutdown and initialization errors, plus the two config-store subscriber exception logs. Placeholders are PascalCase; rendered text and arguments are unchanged, while structured property keys change case. The cleared full-solution scan has S6678=0. The scoped independent review passed; downstream case-sensitive log consumers may need to adjust structured property-name matches.
- S1133 triage found four unique intentional `[Obsolete]` sites (LightFrameLogging.Configure, DefaultConfiguration.AddApplication<TApplication>, and both Topshelf ServiceFactory classes). Their next-major removal guidance is deliberate; deleting the APIs now would remove legacy integration surfaces, and stripping attributes would hide migration advice. No suppression or removal was applied. Owner follow-up (2026-10-27): defer removal because internal projects may depend on these APIs; keep the APIs, existing deprecation markers, and warnings visible. See `agent-docs/Warning-Cleanup-OpenItems.md` §3.
- Final warning-policy verification after group77: the custom project-wide `NoWarn` list (MA0002, MA0011, MA0056, MA0074, S108, S1854, S2326, S6580, S6678) was removed after the cleared scan showed no analyzer diagnostics for those IDs. `WarningsNotAsErrors` now contains only S1133; no custom project-wide analyzer `NoWarn` IDs remain (the SDK defaults are untouched). Debug and Release rebuilds succeeded with 0 errors and 8 S1133 warning instances (four unique locations per TFM); both full test runs passed 269/269. The fresh cleared Release scan reports S1133=4 unique locations and S6678=0. This records the pre-commit verification snapshot; no packages were published or pushed.

## Modernization-audit remediation — point 1 (2026-10-27)

The owner requested the remaining-task order recorded in `agent-docs/modernization-audit/README.md` and authorized point 1 only. A-009 is fixed: an explicit JSON-null section is classified as unbindable, quarantined to `.bad.json`, and repaired while preserving siblings. A-008's latest implementation races pending startup/initialization against stop, cancels the run-scoped token, treats `Stopped` as post-shutdown, observes late faults, and detaches the handler. If work remains pending, deferred cleanup retains the service, cancellation source, and instance lock until it settles, then disposes/releases; a never-settling operation keeps the lock held to prevent overlap. Release/Debug rebuilds passed with 0 errors and 8 existing S1133 warning instances; each checked-in MTP suite passed 279 tests (net8.0 140; net10.0 139), 0 failed/skipped. Round 5 final independent audit found no blocking defect in A-008/A-009; it noted only a non-blocking risk that synchronous cancellation callbacks could delay stop notification. No such callback was identified in the reviewed diff. CI success is not a gate, point 2 is now authorized, points 3–6 remain recommended/unauthorized, and no package was published. Point 1 was committed as `62e6424` without a push.

## A-008 independent-audit follow-up (2026-10-27)

The first independent audit found that subscribing to `Stopped` before startup still left `RunAsync` blocked if `StartAsync` or `WaitForInitializationAsync` remained pending after stop. The runner now races both operations against the stop task and observes late faults; the `finally` path removes the handler. New regression tests cover stop during blocked startup and blocked initialization; a targeted removal of the start-race branch caused its test to time out, and the source was restored byte-identically. Debug/Release rebuilds passed with 0 errors and 8 existing S1133 warning instances; the checked-in MTP full suite passed 277/277 in each configuration across net8.0/net10.0. The second audit found a test-role attribution ambiguity; it is corrected below. A final independent audit is pending; no CI gate or package publish was used.

## A-008 audit round 2 — regression evidence clarification (2026-10-27)

The second independent reviewer reported that A-008 and A-009 appear resolved in source but flagged that the README had called the pending-initialization test the original lost-event regression. The original is `RunAsync_Completes_WhenServiceStopsDuringInitialization`; its fake now creates a completed initialization task, raises `Stopped`, then returns the task. Separate tests cover stop while startup or initialization remains pending. The original test failed against unmodified HEAD `148d794` with `TimeoutException`; `ServiceFactory.cs` was restored byte-identically afterward. Final Release/Debug rebuilds passed with 0 errors and 8 existing S1133 warning instances; both MTP full runs passed 277/277 across net8.0/net10.0. Final independent re-audit pending at that snapshot.

## A-008 independent audit round 3 — stop completion and ownership (2026-10-27)

The third independent audit found the Stopped notification could precede completion of host/application shutdown. The fourth found pending operations could outlive service disposal and lock release when they ignored cancellation. The latest fix moves GenericService's notification after awaited shutdown, passes and cancels a run-scoped token, and transfers ownership of the outstanding task, service, and instance lock to deferred cleanup until the task settles; no same-instance overlap is allowed. The pending-start test verifies real lock contention, and disposal occurs only after the operation completes. Focused tests passed 4/4. After deferred ownership was added, Release/Debug rebuilds passed with 0 errors and 8 existing S1133 warnings; full MTP suites passed 279/279 each (net8.0 140; net10.0 139), 0 failed/skipped. Round 5 final independent audit found no blocker. Its non-blocking suggestion is that a synchronous cancellation callback could delay stop notification; no such callback was identified in the reviewed diff. At that audit snapshot, points 2–6 remained unauthorized; point 2 was authorized later as recorded below. CI is not a gate, and no package was published.

## Modernization-audit remediation — point 2 (2026-10-27)

A-002 is fixed: `DefaultConfiguration.AddModulesAndPlugins` scans a separately configured `PluginsFolderPath` even when `ModulesFolderPath` is absent. The regression asserts the independent plugin DLL is attempted and registered; it failed before the production change and passed after on both target frameworks. A-003 is fixed: `WebOwnerRegistry.IsPathDisabled` now matches only the exact base href or a slash-delimited descendant, normalizes trailing slashes, retains case-insensitive matching, and preserves root-owner behavior. The direct boundary test and TestServer `/alphabet/asset.js` route regression both failed before the fix and passed after on net8.0/net10.0. Release and Debug whole-solution rebuilds passed with 0 errors and 8 existing S1133 warning instances; full checked-in MTP suites passed 283/283 per configuration, 0 failed/skipped. Point 1 was committed as `62e6424` and not pushed. Point-2 changes were uncommitted/unstaged at that snapshot; they were subsequently committed locally as `982e473` and not pushed. The requested independent audit completed 2026-10-28 with no blockers; its only suggestion was an optional case-variation test assertion, not added because production matching retains OrdinalIgnoreCase. Points 3–6 remained recommended/unauthorized at that snapshot; CI is not a gate and no package was published.

## Modernization-audit remediation — point 3 (2026-10-28)

Point 2 was committed locally as `982e473` (`fix: correct plugin discovery and owner path boundaries`); no push was requested. Point 3 was authorized afterward and is implemented and verified. The requested independent read-only audit completed 2026-10-28 with no blockers or logic errors; the reviewer did not build or run tests. Point-3 changes were later committed locally as `abb44a2` and not pushed. The new coverage exercises the real `ModuleLoadContext.Load` dependency chain, host-linked startup/shutdown cancellation, shared-file repair for multiple unbindable owners, the production `WebModule.ConfigureAppInternal` pipeline including plugin asset/MVC/SPA/SignalR paths, direct loopback OTLP/HTTP protobuf trace delivery, web/bootstrap telemetry emission, and A-005 pre-canceled health-check behavior. The only production behavior change in point 3 is immediate cancellation for an already-canceled health-check token; the other point-3 changes are tests/fixtures. The trace transport test does not cover metrics/logs; Windows service/systemd and external collector behavior remain unverified. Release and Debug whole-solution rebuilds each passed with 0 errors and 8 existing S1133 warning instances; each checked-in MTP suite passed 299 total, 0 failed/skipped across net8.0/net10.0. CI success is not a gate, no package was published, and points 4–6 remained unauthorized at that point-3 snapshot.

## Modernization-audit remediation — point 4 (2026-10-28)

Point 3 was committed locally as `abb44a2` after its tests/docs and independent audit were complete; it was not pushed. Point 4 was authorized afterward. A-010 was corrected in the migration guide and the round-12 response record: examples are outside shared build props but remain under root CPM. A-011's migration-guide rule mapping now distinguishes CA2254, CA2017, CA1727 and CA1848; analyzer policy did not change. A-006 now uses a shared root README included at package root by `Directory.Build.targets` for packable libraries; the README lists all 12 package IDs. The Release pack succeeded and every one of 12 `.nupkg` files was inspected for readme metadata and a non-empty `README.md`. No package was published. The independent read-only point-4 audit completed 2026-10-28 with no blockers or logic errors; the reviewer did not build or run tests. Its documentation notes were addressed. Final verification after the read-only audit: Release `dotnet build Xpleria.LightFrame.slnx --no-restore --configuration Release -t:Rebuild` and Debug `dotnet build Xpleria.LightFrame.slnx --no-restore --configuration Debug -t:Rebuild` each succeeded with 0 errors and 8 existing S1133 warning instances. Release `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage --results-directory C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-tests/release` and Debug `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Debug --coverage --results-directory C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-tests/debug` each passed 299 tests, 0 failed/skipped across net8.0 and net10.0. Result artifacts were written under `C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-tests/{release,debug}`. No package was published. Point-4 changes remain uncommitted/unpushed at this closeout snapshot; points 5–6 were unauthorized at that time.

## Modernization-audit remediation — point 5 (2026-10-28)

Point 4 was committed locally as `d49e190`, not pushed. The owner then authorized point 5. A-014's 29 same-major update entries across 28 package IDs were applied using current stable NuGet flat-container results; all 49 central pins were rechecked with zero same-major lagging pins. Twelve net10 Microsoft.Extensions pins and TestHost net10 moved to 10.0.14; TestHost net8 to 8.0.33; JsonSchema.Net to 9.5.0; NLog.Extensions.Logging to 6.2.2; Newtonsoft.Json to 13.0.4; all OpenTelemetry packages to 1.20.1; SourceLink/NetAnalyzers to 10.0.403; Meziantou to 3.0.317; Roslynator to 5.0.1; xunit.v3 to 4.0.2; and CodeCoverage to 18.12.0. Scrutor remains 6.1.0; no major upgrades were made.

Restore succeeded. Release/Debug rebuilds succeeded with 0 errors and 8 existing S1133 warning instances; the full suites passed 299/299 per configuration with 0 failed/skipped across net8.0/net10.0. The 19-project vulnerability query returned no vulnerable packages. Release pack produced 12 nupkg and 12 snupkg; README and updated dependency metadata were inspected. Nothing was published. The independent point-five read-only audit passed on 2026-10-28 with no blockers, logic/documentation errors, or suggestions. The reviewer inspected `git diff HEAD` and all six changed files, without restore/build/test/pack/edit/commit/push/publish. Point 5 was subsequently committed locally as `14aa27a`, not pushed.

## Modernization-audit point 6 — pre-release decision-gate assessment (2026-10-28)

The owner authorized point 6 after point 5. The codebase review confirms the Newtonsoft inventory is evidence plus recommendation, not a final boundary decision; core's legacy public API and persistence path still use Newtonsoft, while the new Configuration package does not. The previously approved format ruling removes YAML and retains JSON-only behavior with a future extension point; the current binder/lifecycle are JSON-specific and expose no third-party format-provider registration. NuGet.org automatically repository-signs uploads; author signing is an additional control, while customer/organizational requirements are not represented in the repository. The pipeline gates publishing on `PUBLISH_ENABLED`; its current external value was not inspected. No P6 code, package, pipeline, signing, or publication changes were made. Owner decisions on the Newtonsoft boundary and the intended format-extension contract, plus confirmation of any customer/organizational author-signing requirement, are needed before closing P6. See the modernization README and `Progress-Phase-7.md`; independent P6 audit remains pending until implementation is complete.
