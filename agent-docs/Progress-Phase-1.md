# Phase 1 progress (revised)

Log of what has actually landed, with the verification evidence. The plan lives in
[Phase-Plan.md](Phase-Plan.md); the detailed spec it defers to is `docs/upgrade/00–10`. The
project's own progress log is `docs/internal/journal.md` — this file is the phase-level view.

Status: **P1 complete and gated. P2 (hosting spine + load moment) complete — see Progress-Phase-2.md.**

> **Note (review round 2):** the previously logged gate numbers (0 errors / 73 warnings,
> 16/16 tests) were not reproducible — Release Rebuild at commit `0c409bb` actually failed
> with MA0025 on `IApplicationContext.Root`. The numbers below were re-verified from a clean
> tree after the round-2 fixes.

---

## P1 — The resolution seam · ✅ complete

**Constraint honoured: additive only.** `Constants` remains available as a shim but is now
marked `[Obsolete]` (nothing in the framework reads it anymore); `BaseApplication`'s ctor is
untouched. The only new production types are `ILightFramePaths` and its implementation
`LightFramePaths`; everything else is wiring.

### Review round 2 (post-review fixes, this tree)

1. **Constants shim marked `[Obsolete]`** — no framework code reads `Constants.*`; the doc
   comment now says so and points at the `LightFrame:*` keys / `ILightFramePaths`. The shim's
   `OptionSet`s stay as the canonical help-text switch definitions.
2. **Misleading tests deleted** — the two `..._FailsWithRevertedLogic` tests were copies that
   admitted (in comments) they would not fail if the logic were reverted.
3. **Scanner tests cover the production path** — all scanner tests now pass `ILightFramePaths`
   explicitly (the 3-arg overload; the `paths = null` fallback is gone from it). The
   `BuildServiceProvider` fallback lives only in two new `[Obsolete]` overloads, pinned by
   `AddModulesAndPlugins_WithoutPaths_ResolvesPathsFromServiceProvider`.
4. **`BuildConfiguration` rough edges** — a constants file now only sets the keys it actually
   contains (no more defaults clobbering env/appsettings); argument-parse errors are logged
   instead of swallowed; `LightFramePaths` reads the unprefixed fallback for *every* key (env
   `LightFrame_ModulesFolderPath` works, not just `LightFrame_Instance`).
5. **Duplication removed** — `GenericService.ConfigureBaseServices(services, configuration)`
   is the single implementation; the self-host variant passed its pre-built configuration
   into it and `ConfigureBaseServicesWithConfiguration` was deleted. `AssemblyResolver.Paths`
   is assigned once (before the scanner runs).
6. **Test isolation** — env-var / real-pipeline tests moved to `BuildConfigurationTests`,
   a `DisableParallelization` collection; added a `ConfigFolderPath` assertion and regression
   tests for items 4's fixes.
7. **Notes** — warning baseline corrected and recorded below; numbering fixed.

### Commits

| Commit | Contents |
|---|---|
| `7cc8094` | Phase 1: Replace static Constants with DI-friendly ILightFramePaths (initial) |
| `d065402` | docs: Add Phase 1 progress log; update Phase 0 status |
| `0c409bb` | Phase 1 fixes: Restore config folder semantics, map CLI args, fix AssemblyResolver timing, scanner API, add instance-resolution tests |

### Gate (re-verified from a fully clean tree — all `obj`/`bin` removed)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution) | **0 errors, 66 warnings** — warning baseline, see below |
| `dotnet test -c Release` | **15/15 passed** (6 scanner + 3 constants + 6 BuildConfiguration) |

**Warning baseline (Release Rebuild, both TFMs; the review asked for a per-phase baseline):**

| Diagnostic | Count (per TFM) | Owner |
|---|---|---|
| S2139 | 18 | Phase 6 (logging/observability — execution numbering; the plan's Phase 4) |
| MA0134 | 16 | Phase 2 (hosting/DI) |
| S3881 | 8 | Phase 2 (lifetimes) |
| S6444 | 6 | Phase 3 (input handling) |
| S1133 | 3 | **New in round 2** — the three deliberate deprecations (Constants shim, two scanner fallback overloads); removal lands with the P2 hosting spine |
| MA0009 | 6 | Phase 3 (configuration/input handling) |
| S4036 | 4 | Phase 5 (web/process launching) |
| S1699 | 2 | Phase 2 (hosting/DI) |

The earlier "62 → 73 warnings, zero new" claim was wrong: the tree at `0c409bb` did not build
clean in Release (MA0025 error on the throwing `Root` default interface member — now pragma'd
with justification). After the round-2 fixes the only *new* warnings are the three S1133
deprecation notices, which are intentional and tracked above.

### What landed (revised)

**1. `ILightFramePaths` abstraction + `LightFramePaths` implementation** (new files)
- `src/Xpleria.LightFrame.Abstractions/ILightFramePaths.cs` — exposes `ConfigFolderBasePath`, `ConfigFolderName`, `ConfigFolderPath`, `Instance`, `InstanceFolderName`, `ModulesFolderPath`, `PluginsFolderPath`, `DependenciesFolderName`, `ApplicationDevConfigFileName`, `ApplicationUserSettingsFileName`
- `src/Xpleria.LightFrame/LightFramePaths.cs` — constructs values from `IConfiguration` with `ConstantsConfig` defaults as fallback; computes derived paths

**2. `DefaultConfiguration.BuildConfiguration()` — centralized configuration builder**
- Parses `--instance`/`-i` and `--constants`/`-c` with switch mappings
- Loads constants file if specified, maps all properties including `Instance` to `LightFrame:` prefix
- Adds environment variables with `LightFrame_` prefix (e.g., `LightFrame_Instance` → `Instance`)
- Adds appsettings.json
- Adds raw command line args as fallback for backward compatibility
- This is the **single writer** for configuration

**3. `DefaultConfiguration.AddLightFramePaths(IServiceCollection, IConfiguration)`**
- Registers `ILightFramePaths` as a singleton factory that reads configuration at resolution time
- Binds `ConstantsConfig` from the `LightFrame` configuration section

**4. Removed `Constants.Initialize()` from all `ServiceFactory` entry points**
- `src/Xpleria.LightFrame/ServiceFactory.cs` (both `Run` and `RunAsync`)
- `src/Xpleria.LightFrame.Topshelf/ServiceFactory.cs` (both `Run` and `RunAsync`)
- `src/Xpleria.LightFrame.SelfHost/ServiceFactory.cs` (both `RunSelfHostApplication` and `RunSelfHostApplicationAsync`)
- `src/Xpleria.LightFrame.SelfHost.Topshelf/ServiceFactory.cs` (both `RunSelfHostApplication` and `RunSelfHostApplicationAsync`)

**5. `AssemblyResolver` updated to use `ILightFramePaths` via DI**
- Added static `Paths` property of type `ILightFramePaths?`
- `ComponentResolver` now reads `paths.ModulesFolderPath` and `paths.DependenciesFolderName` instead of `Constants.ModulesFolderPath` and `Constants.DependenciesFolderName`
- Set via `AssemblyResolver.Paths = provider.GetRequiredService<ILightFramePaths>()` in `GenericService.InitApplicationAsync`

**6. `GenericService.ConfigureBaseServices` — single configuration build, paths set before scanner**
- Uses `DefaultConfiguration.BuildConfiguration()` for centralized config with switch mappings
- Registers paths via `AddLightFramePaths` first
- Creates `LightFramePaths` instance for scanner (avoids `BuildServiceProvider` in scanner)
- Sets `AssemblyResolver.Paths` early, before scanner runs
- Passes paths to `AddModulesAndPlugins` to avoid `BuildServiceProvider` call

**7. `GenericSelfHostService.InitApplicationAsync` — uses pre-built configuration**
- Builds configuration once using `DefaultConfiguration.BuildConfiguration()`
- Creates `LightFramePaths` to get config folder path for dev config loading
- Passes pre-built configuration to `GenericService.ConfigureBaseServices(services, configuration)` (single shared implementation, added in review round 2)
- Avoids building configuration twice

**8. `DefaultConfiguration.AddModulesAndPlugins` — requires explicit `ILightFramePaths`**
- The 3-arg overload takes paths as a required parameter (no `BuildServiceProvider` call)
- The no-paths overloads (1-arg and 2-arg) are `[Obsolete]` and keep resolving paths from the DI container for backward compatibility

**9. Added Microsoft.Extensions.Configuration packages**
- `Microsoft.Extensions.Configuration`
- `Microsoft.Extensions.Configuration.Json`
- `Microsoft.Extensions.Configuration.CommandLine`
- `Microsoft.Extensions.Configuration.EnvironmentVariables`
- Pinned per TFM in `Directory.Packages.props` (8.0.0 for net8.0, 10.0.12 for net10.0)

**10. `IApplicationContext.Root` — default interface member**
- Changed from required property to default interface member throwing `NotImplementedException`
- Prevents breaking external implementers
- The intentional throw is pragma'd (MA0025) — Release otherwise fails to build

**11. `ModuleScannerTests` / `BuildConfigurationTests` (final state after round 2)**
- All 6 scanner tests pass `ILightFramePaths` explicitly to the 3-arg `AddModulesAndPlugins`; none touch static `Constants` state
- 6 tests moved to `BuildConfigurationTests` (own `DisableParallelization` collection — they set env vars and read the real environment/appsettings):
  - `LightFramePaths_InstanceFolderName_ReadsFromEnvironmentVariable` — env var support, plus a `ConfigFolderPath` assertion
  - `LightFramePaths_ReadsUnprefixedEnvironmentVariables` — unprefixed fallback works for every key (round 2)
  - `BuildConfiguration_MapsInstanceArgument` / `_MapsShortInstanceArgument` — `-i`/`--instance` mapping
  - `BuildConfiguration_LoadsConstantsFile` — `--constants` file loading
  - `BuildConfiguration_ConstantsFile_DoesNotOverrideEnvironmentWithDefaults` — constants file only sets keys it contains (round 2)
  - (`LightFramePaths_InstanceFolderName_IsEmpty_WhenNoInstanceSpecified` and `_ReturnsInstance_WhenInstanceSpecified` stay in `ModuleScannerTests` — they need no environment)
- 1 test pins the `[Obsolete]` `BuildServiceProvider` fallback: `AddModulesAndPlugins_WithoutPaths_ResolvesPathsFromServiceProvider`

**12. Fixed behavior regressions from initial implementation**
- **Config folder semantics restored**: `InstanceFolderName` returns empty string when no instance specified (was incorrectly returning "default"), matching old `Constants.GetInstanceFolder` behavior. `Instance` returns "default" for identification.
- **Command-line arguments mapped**: `--instance`/`-i` → `LightFrame:Instance`, `--constants`/`-c` → loads constants file
- **Constants shim**: the class is still callable but is now `[Obsolete]` — nothing in the framework reads `Constants.*` or acts on `Initialize`; apps must configure via the `LightFrame:*` keys and resolve `ILightFramePaths` (round 2)
- **AssemblyResolver.Paths set early**: Set before scanner runs, not after
- **Single writer enforced**: Configuration built in one place (`BuildConfiguration`), paths passed to scanner

### Verification details

**Build output** (Release Rebuild, clean tree, after round-2 fixes):
```
    66 Warning(s)
    0 Error(s)
```
Breakdown and per-phase ownership: see the Gate table above. The three S1133 warnings are the
deliberate Phase 1 deprecations; everything else is the Phase 0 baseline.

**Test output**:
```
Test run summary: Passed!
  total: 15
  failed: 0
  succeeded: 15
  skipped: 0
```
- 6 `ModuleScannerTests` (scanner regression tests, explicit paths, incl. the fallback pin)
- 3 `ConstantsTests` (obsolete Constants shim compatibility behaviour)
- 6 `BuildConfigurationTests` (instance resolution, env vars, constants file)

### What did NOT change (by design)

- `Constants` class — still callable for backward compatibility, but `[Obsolete]` and no longer read by the framework (round 2)
- `BaseApplication` ctor — untouched
- Module scanner logic — still reads folders from `ILightFramePaths`, now always via the required parameter
- Configuration package — not built (Phase 4)
- `IComponentConfig` — not added (Phase 4)
- Web stack — untouched (Phase 5)

### Analyzer rules impacted

Phase 1 code touches the same hotspots that Phase 0 demoted. No new findings in Phase 1 code itself:
- `MA0134` (Observe result of async calls) — in `GenericService.InitApplicationAsync` we await `Application.InitAsync`, result observed
- `S3881` (IDisposable pattern) — not touched; flagged in `ApplicationService`, `SelfHostService`, `GenericSelfHostService` from prior code

### Where P2 starts

P2 (Hosting spine + load moment) now has the resolution seam it needs. It will:
- Introduce `ILoadableElement` with default interface members
- Define the four moments: compose → load → pipeline → start
- Replace `BaseApplication`'s ctor `IServiceProvider` parameter with a single `Build()` + load moment
- Add per-instance file lock
- Add `ConfigureAppInternal(WebApplication)` seam for the web pipeline body swap in P5
- Remove the three P1 deprecations the hosting spine replaces: the `Constants` shim and the two `[Obsolete]` scanner `BuildServiceProvider` fallback overloads (the only new S1133 warnings in the P1 baseline)
- Fix the remaining P1-baseline findings owned by P2: S3881 (lifetimes, 8×), MA0134 (DI, 16×), S1699 (2×), MA0136 (2×), S4035 (1×)

The `ILightFramePaths` contract landed in P1 is now consumed by P2, P3, P4 per the anti-overhaul rules table in Phase-Plan.md.
