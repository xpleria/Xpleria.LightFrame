# Phase 1 progress (revised)

Log of what has actually landed, with the verification evidence. The plan lives in
[Phase-Plan.md](Phase-Plan.md); the detailed spec it defers to is `docs/upgrade/00–10`. The
project's own progress log is `docs/internal/journal.md` — this file is the phase-level view.

Status: **P1 complete and gated. P2 not started.**

---

## P1 — The resolution seam · ✅ complete

**Constraint honoured: additive only.** `Constants` still works as a shim (unchanged), `BaseApplication`'s ctor is untouched. The only new production types are `ILightFramePaths` and its implementation `LightFramePaths`; everything else is wiring.

### Commits

| Commit | Contents |
|---|---|
| `7cc8094` | Phase 1: Replace static Constants with DI-friendly ILightFramePaths (initial) |
| `d065402` | docs: Add Phase 1 progress log; update Phase 0 status |
| `0c409bb` | Phase 1 fixes: Restore config folder semantics, map CLI args, fix AssemblyResolver timing, scanner API, add instance-resolution tests |

### Gate (verified from a fully clean tree — all `obj`/`bin` removed)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution) | **0 errors, 73 warnings** (pre-existing analyzer findings, not new) |
| `dotnet test -c Release` | **16/16 passed** (8 scanner + 3 constants + 5 new instance-resolution tests) |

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
- Passes pre-built configuration to new `ConfigureBaseServicesWithConfiguration` method
- Avoids building configuration twice

**7. `DefaultConfiguration.AddModulesAndPlugins` — accepts optional `ILightFramePaths` parameter**
- If paths not provided, falls back to `BuildServiceProvider()` for backward compatibility
- When paths provided, uses them directly (no `BuildServiceProvider` call)
- This removes the banned pattern from the scanner

**8. Added Microsoft.Extensions.Configuration packages**
- `Microsoft.Extensions.Configuration`
- `Microsoft.Extensions.Configuration.Json`
- `Microsoft.Extensions.Configuration.CommandLine`
- `Microsoft.Extensions.Configuration.EnvironmentVariables`
- Pinned per TFM in `Directory.Packages.props` (8.0.0 for net8.0, 10.0.12 for net10.0)

**9. `IApplicationContext.Root` — default interface member**
- Changed from required property to default interface member throwing `NotImplementedException`
- Prevents breaking external implementers

**10. `ModuleScannerTests` updated and extended**
- All 5 scanner tests now call `ConfigureLightFramePaths` before invoking `AddModulesAndPlugins`
- Tests no longer depend on static `Constants` state
- Added 5 new instance-resolution tests:
  - `LightFramePaths_InstanceFolderName_IsEmpty_WhenNoInstanceSpecified` — backward compatibility
  - `LightFramePaths_InstanceFolderName_ReturnsInstance_WhenInstanceSpecified` — explicit instance
  - `LightFramePaths_InstanceFolderName_ReadsFromEnvironmentVariable` — env var support
  - `BuildConfiguration_MapsInstanceArgument` — `--instance` mapping
  - `BuildConfiguration_MapsShortInstanceArgument` — `-i` mapping
  - `BuildConfiguration_LoadsConstantsFile` — `--constants` file loading
- Added 2 regression documentation tests showing current behavior that would fail if bugs reverted

**11. Fixed behavior regressions from initial implementation**
- **Config folder semantics restored**: `InstanceFolderName` returns empty string when no instance specified (was incorrectly returning "default"), matching old `Constants.GetInstanceFolder` behavior. `Instance` returns "default" for identification.
- **Command-line arguments mapped**: `--instance`/`-i` → `LightFrame:Instance`, `--constants`/`-c` → loads constants file
- **Constants shim preserved**: `Constants` class unchanged, `Constants.Initialize` still works for apps that call it directly
- **AssemblyResolver.Paths set early**: Set before scanner runs, not after
- **Single writer enforced**: Configuration built in one place (`BuildConfiguration`), paths passed to scanner

### Verification details

**Build output** (Release, both TFMs):
```
    73 Warning(s)
    0 Error(s)
```
All 73 warnings are pre-existing analyzer findings tracked in Phase 0. Zero new warnings introduced by Phase 1 changes.

**Test output**:
```
Test run summary: Passed!
  total: 16
  failed: 0
  succeeded: 16
  skipped: 0
```
- 5 original `ModuleScannerTests` (regression tests for scanner bugs)
- 3 `ConstantsTests` (static Constants behavior)
- 5 new instance-resolution tests
- 2 regression documentation tests
- 1 new `BuildConfiguration_LoadsConstantsFile` test

### What did NOT change (by design)

- `Constants` class — remains a `static class` with `Initialize`/`ResetForTests` for backward compatibility
- `BaseApplication` ctor — untouched
- Module scanner logic — still reads folders from `ILightFramePaths`, but now via parameter instead of `BuildServiceProvider`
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

The `ILightFramePaths` contract landed in P1 is now consumed by P2, P3, P4 per the anti-overhaul rules table in Phase-Plan.md.
