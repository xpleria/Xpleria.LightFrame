# Phase 1 progress

Log of what has actually landed, with the verification evidence. The plan lives in
[Phase-Plan.md](Phase-Plan.md); the detailed spec it defers to is `docs/upgrade/00–10`. The
project's own progress log is `docs/internal/journal.md` — this file is the phase-level view.

Status: **P1 complete and gated. P2 not started.**

---

## P1 — The resolution seam · ✅ complete

**Constraint honoured: additive only.** `Constants` still works as a shim (unchanged), `BaseApplication`'s ctor is untouched. The only new production types are `ILightFramePaths` and its implementation `LightFramePaths`; everything else is wiring.

### Commit

| Commit | Contents |
|---|---|
| `7cc8094` | Phase 1: Replace static Constants with DI-friendly ILightFramePaths |

### Gate (verified from a fully clean tree — all `obj`/`bin` removed)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution) | **0 errors, 62 warnings** (pre-existing analyzer findings, not new) |
| `dotnet test -c Release` | **8/8 passed** |

### What landed

**1. `ILightFramePaths` abstraction + `LightFramePaths` implementation** (new files)
- `src/Xpleria.LightFrame.Abstractions/ILightFramePaths.cs` — exposes `ConfigRoot`, `InstanceName`, `ModulesFolderPath`, `PluginsFolderPath`, `DependenciesFolderName`, `DependenciesFolderPath`
- `src/Xpleria.LightFrame/LightFramePaths.cs` — constructs values from `IConfiguration` with `ConstantsConfig` defaults as fallback; computes derived paths

**2. `DefaultConfiguration.AddLightFramePaths(IServiceCollection, IConfiguration)`**
- Registers `ILightFramePaths` as a singleton factory that reads configuration at resolution time
- Binds `ConstantsConfig` from the `LightFrame` configuration section
- This is the **single writer** for every "where does X come from" question

**3. Removed `Constants.Initialize()` from all `ServiceFactory` entry points**
- `src/Xpleria.LightFrame/ServiceFactory.cs` (both `Run` and `RunAsync`)
- `src/Xpleria.LightFrame.Topshelf/ServiceFactory.cs` (both `Run` and `RunAsync`)
- `src/Xpleria.LightFrame.SelfHost/ServiceFactory.cs` (both `RunSelfHostApplication` and `RunSelfHostApplicationAsync`)
- `src/Xpleria.LightFrame.SelfHost.Topshelf/ServiceFactory.cs` (both `RunSelfHostApplication` and `RunSelfHostApplicationAsync`)

**4. `AssemblyResolver` updated to use `ILightFramePaths` via DI**
- Added static `Paths` property of type `ILightFramePaths?`
- `ComponentResolver` now reads `paths.ModulesFolderPath` and `paths.DependenciesFolderName` instead of `Constants.ModulesFolderPath` and `Constants.DependenciesFolderName`
- Set via `AssemblyResolver.Paths = provider.GetRequiredService<ILightFramePaths>()` in `GenericService.InitApplicationAsync`

**5. Added Microsoft.Extensions.Configuration packages**
- `Microsoft.Extensions.Configuration`
- `Microsoft.Extensions.Configuration.Json`
- `Microsoft.Extensions.Configuration.CommandLine`
- `Microsoft.Extensions.Configuration.EnvironmentVariables`
- Pinned per TFM in `Directory.Packages.props` (8.0.0 for net8.0, 10.0.12 for net10.0)

**6. `ModuleScannerTests` updated to configure `ILightFramePaths`**
- Added `ConfigureLightFramePaths` helper using `AddInMemoryCollection`
- All 5 scanner tests now call it before invoking `AddModulesAndPlugins`
- Tests no longer depend on static `Constants` state

### Verification details

**Build output** (Release, both TFMs):
```
    62 Warning(s)
    0 Error(s)
```
All 62 warnings are pre-existing analyzer findings tracked in Phase 0 (MA0009, MA0134, S1699, S2139, S3881, S4036, S6444). Zero new warnings introduced by Phase 1 changes.

**Test output**:
```
Test run summary: Passed!
  total: 8
  failed: 0
  succeeded: 8
  skipped: 0
```
All 5 `ModuleScannerTests` + 3 `ConstantsTests` pass.

### What did NOT change (by design)

- `Constants` class — remains a `static class` with `Initialize`/`ResetForTests` for backward compatibility
- `BaseApplication` ctor — untouched
- Module scanner logic — still reads folders from `ILightFramePaths` (via `DefaultConfiguration.AddModulesAndPlugins`), but the scanner implementation itself is unchanged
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