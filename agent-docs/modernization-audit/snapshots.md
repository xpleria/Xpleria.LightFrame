# Audit snapshots

## Snapshot 1 — initial audit

- Branch: `feature/modernization`
- HEAD: `55277c5` — `Phase 7: packaging - git-derived versions, SourceLink, publish pipeline (publishing deferred)`
- Upstream: `origin/feature/modernization` at `371a92f`; local branch ahead by 4.
- Default branch available locally: `origin/master` (`712bdbf`), not `origin/main`.
- Relationship to `origin/master`: ancestor check succeeds; 23 commits from `origin/master` to HEAD.
- Initial tree status: clean.
- At the end of this snapshot, only the audit files under this folder are newly untracked; no runtime/project source was modified.

## Commands and observed results

| Command / probe | Result |
|---|---|
| `dotnet build Xpleria.LightFrame.slnx -c Release -t:Rebuild` (fresh suppression check) | Passed, 0 errors, 28 unique warnings: S1133=8, S2139=16, S4036=4 across the two TFMs. No current MA0134/S1699/S3881/MA0009/S6444 diagnostics. The full log repeats warnings in the summary, yielding 16/32/8 raw matches and explaining the stale Phase 6 counts (A-013). |
| Read-only A-004 re-scope against `WebModule`2.cs` | A-004 is specifically plugin embedded `WebRoot` mounting with `RequestPath=GetBaseHref()` (`:126–133`); the host physical `WebRoot` mount uses empty request path (`:136–144`). The integrated request behavior remains untested; no defect inferred. |
| Read-only `docs/upgrade/00–10` mechanism/API sweep | No additional concrete source/config contradictions found beyond A-007, A-010, A-011, and A-014. Excluded intentional target-state differences; historical baseline claims, external API docs and live behavior were not exhaustively verified. |

| `dotnet test Xpleria.LightFrame.slnx -c Release` | Initial run failed before discovery; fresh rerun after Release rebuild passed 217/217 (net8.0 + net10.0). Cause of initial failure not established; see A-001. |
| `dotnet test Xpleria.LightFrame.slnx --no-build -c Release` | Passed: 217/217 (net8.0 + net10.0). |
| `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage` | Exact checked-in CI test command rerun after the fresh rebuild and package scan: passed 217 total, 0 failed, 0 skipped; produced two `.coverage` artifacts under `TestResults/`. |
| Isolated scanner/owner-registry probe (source in Hermes scratch `lf-audit-probes/Program.cs`) | Reproduced A-002: separately configured plugin DLL was not attempted when module root was absent. Reproduced A-003: `/alphabet/asset.js` was classified disabled by owner base `/alpha`. |
| `dotnet list Xpleria.LightFrame.slnx package --vulnerable --include-transitive` | Passed; no vulnerable packages reported across 19 projects. |
| `dotnet pack Xpleria.LightFrame.slnx -c Release --no-restore -o C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-audit-pack` | Passed; isolated output has 12 `.nupkg` + 12 `.snupkg`, all `0.2.0-preview.1`. All have `.nuspec`; no analyzer dependency leak; each symbols package has PDB. NuGet warns packages have no README (A-006). |
| `dotnet list Xpleria.LightFrame.slnx package --outdated --include-transitive` | Completed against NuGet.org. Its `Latest` column includes major-version leaps and is not a compatibility recommendation; see A-014 for same-major pin comparisons and the list of viable candidates. |
| NuGet flat-container same-major comparison of `Directory.Packages.props` | Found current updates in net10 Microsoft.Extensions/TestHost (10.0.12→10.0.13), net8 TestHost (8.0.2→8.0.32), NLog, Newtonsoft.Json, OTel, SourceLink/NetAnalyzers, analyzers, xunit.v3 and CodeCoverage. No update applied; see A-014. |

| `dotnet test Xpleria.LightFrame.slnx -c Release --coverage` (rerun after cross-cutting refresh) | Passed: 217 total, 0 failed, 0 skipped across net8.0/net10.0; produced two `.coverage` artifacts under `TestResults/`. |
| `dotnet test test/Xpleria.LightFrame.Tests/Xpleria.LightFrame.Tests.csproj -c Release --no-restore --filter FullyQualifiedName~WebPipelineTests` | Passed: 8/8, 0 failed across net8.0 and net10.0. Existing tests manually assemble gate/fallback paths; does not verify `WebModule.ConfigureAppInternal` production composition. |
| Isolated `WaitForStoppedAsync` race probe (`lf-audit-probes/Program.cs` in Hermes scratch) | Stub sequence first showed `A008 waiter completed after earlier stop=False`; then a real `GenericService<EmptyProbeApplication>` was started, `StopAsync` called, `WaitForInitializationAsync` awaited, and production private waiter invoked. Output: `A008 actual GenericService waiter completed after StopAsync=False`. Mirrors `ServiceFactory.RunAsync` order and reproduces the incomplete wait using the production service/waiter. |
| `dotnet test test/Xpleria.LightFrame.Tests/Xpleria.LightFrame.Tests.csproj -c Release --no-restore --filter FullyQualifiedName~ApplicationHostedServiceTests` | Passed: 2/2, 0 failed across net8.0 and net10.0. Existing test verifies readiness/shutdown but its fixture does not demonstrate cancellation-token behavior. |
| `dotnet test test/Xpleria.LightFrame.Tests/Xpleria.LightFrame.Tests.csproj -c Release --no-restore --filter FullyQualifiedName~ModuleLoadContext_ProbesDependenciesFolder` | Passed: 2/2 across net8.0 and net10.0. Test directly exposes `ProbeFolder`; it does not test entry-assembly resolution through `ModuleLoadContext.Load`. |
| Isolated config lifecycle probe (`lf-audit-probes/Program.cs` in Hermes scratch) | Input `prefs.json` containing `{"probe":null}` to production `EnsureValidConfigFile`; output `A009 explicit-null quarantined=False` and rewritten default section, confirming no `.bad.json` copy. |
| Read-only cross-cutting documentation review | Verified A-007–A-011 against current props/analyzer configuration and referenced docs. Found two additional doc/config mismatches: examples CPM claimed off while props keep it on; CA1727 incorrectly linked to ordinal-template remediation. No build/test run for this review. |
| `git diff --check` | Passed in initial delegated P0–P2 review; this command does not include untracked audit files. |
| `git rev-list --left-right --count origin/master...HEAD` | `0 23`. |

## Known audit limitation

No live Bitbucket pipeline run or publish was triggered. No publish credentials were accessed. The release and dependency configuration was reviewed, the fresh pack/nuspec/symbol output was inspected, and the vulnerability scan reported no vulnerable packages; see `findings.md` for remaining open verification and coverage gaps. The GenericService scratch probe generated `Config/user-settings.json`, `Config/dev-config.json`, and `Config/prefs.json` in the repo working directory via assembly scanning; the three generated files were inspected and removed. Final `git status` shows only the audit folder untracked; no implementation files changed.
