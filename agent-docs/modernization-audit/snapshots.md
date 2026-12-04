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

## Snapshot 2 — authorized point 1 remediation (2026-10-27)

- Branch `feature/modernization`; starting HEAD `148d794`. The point-1 source, test, and documentation changes are uncommitted in the working tree.
- Red-first proof: A-008 regression timed out before the fix; A-009 regression failed because `.bad.json` was absent before the fix. Both tests passed after their respective fixes.
- Focused Release tests: A-008 passed on net8.0 and net10.0; A-009 passed on net10.0; the combined A-008/config-lifecycle group passed 11/11 on net8.0.
- `dotnet build Xpleria.LightFrame.slnx -c Release -t:Rebuild`: passed, 0 errors, 8 existing S1133 warning instances.
- `dotnet build Xpleria.LightFrame.slnx -c Debug -t:Rebuild`: passed, 0 errors, 8 existing S1133 warning instances.
- `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage`: passed, 273 total, 0 failed, 0 skipped; both net8.0 and net10.0 test assemblies passed and emitted two coverage artifacts.
- `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Debug --coverage`: passed, 273 total, 0 failed, 0 skipped; both net8.0 and net10.0 test assemblies passed and emitted two coverage artifacts.
- No CI run or publish was used as a prerequisite; no package was published. The first independent review found an A-008 early-stop gap; see Snapshot 3 for its resolution and re-audit status.

## Snapshot 3 — independent audit follow-up for A-008 (2026-10-27)

- The first independent reviewer found that `ServiceFactory.RunAsync` could still wait indefinitely if `Stopped` arrived while `StartAsync` or `WaitForInitializationAsync` remained pending. The source and regression tests were expanded to race both operations against the subscribed stop task.
- `RunAsync_Completes_WhenStoppedBeforeInitializationCompletes` produced a timeout before the stop-vs-operation race was added. The startup test `RunAsync_Completes_WhenStoppedBeforeStartupCompletes` passed with the implementation; a temporary, targeted removal of the start-race branch made it time out. The original source bytes were restored exactly after that discriminator run.
- `dotnet build Xpleria.LightFrame.slnx -c Release -t:Rebuild`: passed, 0 errors, 8 existing S1133 warning instances.
- `dotnet build Xpleria.LightFrame.slnx -c Debug -t:Rebuild`: passed, 0 errors, 8 existing S1133 warning instances.
- `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage`: passed, 277 total, 0 failed, 0 skipped; both net8.0/net10.0 test assemblies passed and emitted coverage artifacts.
- `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Debug --coverage`: passed, 277 total, 0 failed, 0 skipped; both net8.0/net10.0 test assemblies passed and emitted coverage artifacts.
- `git diff --check` passed after the follow-up. CI success was not used as a gate; no package was published. Independent re-audit pending.

## Snapshot 4 — second audit follow-up for A-008 test evidence (2026-10-27)

- The second independent review found A-008 and A-009 behavior appeared resolved in source, but flagged the README's attribution of the pending-init test as the original lost-event regression. The fixture/comment and documentation now distinguish the original event-before-subscription test from the separate pending-initialization and pending-startup tests.
- The original lost-event test was run with `ServiceFactory.cs` from unmodified HEAD `148d794`; it failed as expected with `TimeoutException` (total 1, failed 1). The current production source was restored byte-identically.
- `dotnet build Xpleria.LightFrame.slnx -c Release -t:Rebuild`: passed, 0 errors, 8 existing S1133 warning instances.
- `dotnet build Xpleria.LightFrame.slnx -c Debug -t:Rebuild`: passed, 0 errors, 8 existing S1133 warning instances.
- `dotnet test Xpleria.LightFrame.slnx --configuration Release --coverage`: passed, 277 total, 0 failed, 0 skipped; both net8.0/net10.0 assemblies passed.
- `dotnet test Xpleria.LightFrame.slnx --configuration Debug --coverage`: passed, 277 total, 0 failed, 0 skipped; both net8.0/net10.0 assemblies passed.
- `git diff --check` passed. No CI gate or package publication was used. A final independent re-audit is pending.

## Snapshot 5 — stop completion and service ownership follow-up (2026-10-27)

- The third independent review found that `GenericService.StopAsync` raised `Stopped` before awaited shutdown completed, so the runner could return and release the single-instance lock before cleanup. It also noted that pending operations were not canceled and an `IDisposable` service was not disposed.
- Remediation: `IService.Stopped` is documented as post-shutdown; `GenericService` raises it after host/application shutdown; `ServiceFactory.RunAsync` passes a run-scoped token to startup and initialization, cancels on stop, observes late faults, detaches the handler, and disposes an `IDisposable` service in `finally`.
- `GenericServiceStopLifecycleTests.StopAsync_RaisesStoppedAfterApplicationShutdownCompletes` blocks application shutdown and verifies the event is withheld until the gate opens. Pending-start and pending-init tests assert cancellation and disposal.
- Focused `GenericServiceStopLifecycleTests` + `ServiceFactoryStopWaitTests` on Release/net10.0: 4 passed, 0 failed.
- Release and Debug whole-solution rebuilds: 0 errors, 8 existing S1133 warning instances each.
- Checked-in MTP Release and Debug full runs: 279 passed, 0 failed, 0 skipped per configuration; targeted per-TFM runs: net8.0 140/140 and net10.0 139/139 in each configuration.
- CI is not a gate and no package was published. Points 2–6 remain recommended and unauthorized. Final independent re-audit pending.

## Snapshot 6 — deferred ownership for non-cooperative operations (2026-10-27)

- The fourth independent audit found the runner could return and dispose a service/release the instance lock while pending startup or initialization ignored cancellation and continued.
- Latest remediation transfers the pending operation, service, run cancellation source, and instance lock to deferred cleanup. The method returns promptly; cleanup waits for the operation, observes faults, then disposes/releases. If the task never settles, the instance lock remains held indefinitely to prevent use-after-dispose and overlap.
- Pending-init and pending-start tests assert the service remains undisposed until the gated operation settles. The pending-start test uses `singleInstanceProcess: true`, invokes a second run under the same `LightFrame_Instance`, and confirms it does not start a second service before the first operation completes.
- Focused Release/net10.0 lifecycle and ServiceFactory tests after this change: 4 passed, 0 failed.
- Release and Debug whole-solution rebuilds after this change passed with 0 errors and 8 existing S1133 warning instances each. The checked-in MTP suites passed 279/279 in both configurations, 0 failed/skipped; targeted per-TFM runs passed net8.0 140/140 and net10.0 139/139 in Release and Debug.
- Round 5 final independent read-only audit found no blocking defect in A-008/A-009. It noted a non-blocking risk: synchronous cancellation callbacks could delay the stop signal; no such callback was identified in the reviewed diff. The audit was read-only; no builds, tests, or CI were run. No package was published; CI is not a gate; points 2–6 remain unauthorized.

## Snapshot 7 — point 2 discovery/routing remediation (2026-10-27)

- Point 1 is committed locally as `62e6424` (`fix: complete stop lifecycle and null config recovery`); no push was requested. Point 2 is authorized and its changes are uncommitted/unstaged.
- **A-002 RED/GREEN:** `AddModulesAndPlugins_MissingModulesFolder_StillScansIndependentPluginFolder` failed before the production fix because the independent plugin DLL was absent from `AttemptedPaths`; it passed after scanning the configured plugin root independently of the modules root, on net8.0 and net10.0.
- **A-003 RED/GREEN:** `OwnerGate_DisabledOwner404s_SiblingServes_EnableRestores` returned 404 for `/alphabet/asset.js` while `/alpha` was disabled; after the segment-boundary fix, the unrelated route remains available. `WebOwnerRegistry_PathMatchingUsesSegmentsAndNormalizesTrailingSlash` also failed before the fix and now verifies exact base path, slash-delimited descendant, sibling-prefix rejection, trailing-slash normalization, and root owner behavior on both TFMs.
- Release and Debug whole-solution rebuilds each passed with 0 errors and 8 existing S1133 warning instances. The exact checked-in MTP command passed 283/283 in each configuration, 0 failed/skipped across net8.0/net10.0. Focused A-002, registry-boundary, and middleware regressions passed on both TFMs.
- The fresh independent audit completed 2026-10-28 with no blockers. Its only suggestion was an optional case-variation assertion; no code or test changes followed the review. CI is not a gate and no package was published.

## Snapshot 8 — owner-authorized point 3 verification (2026-10-28)

- Point 2 was committed locally as `982e473` (`fix: correct plugin discovery and owner path boundaries`); it was not pushed. Point 3 is authorized, implemented and verified, but remains uncommitted/unpushed pending the requested independent audit. Points 4–6 remain unauthorized.
- **Focused regression evidence:** the ALC entry/dependency fixture resolves through the real load chain; host startup/shutdown cancellation tests pass; multiple unbindable owners are repaired from one file; the pre-canceled health-check test passes; the production web composition test passes; direct OTLP/HTTP protobuf trace delivery is received by a loopback listener; bootstrap logging activity is emitted.
- **Negative sensitivity checks:** removing dependency-folder probing made the ALC test fail; bypassing the production web owner gate made the disabled-asset assertion fail; removing the web counter made its `Assert.Contains` fail; removing bootstrap `StartActivity` made its activity assertion fail; removing the trace exporter left the loopback collector without a request and the bounded test failed. Each mutation was restored, and its focused test passed afterward.
- `dotnet build Xpleria.LightFrame.slnx --configuration Release -t:Rebuild`: passed, 0 errors and 8 existing S1133 warning instances.
- `dotnet test Xpleria.LightFrame.slnx --configuration Release --coverage`: passed 299 total, 0 failed, 0 skipped across net8.0/net10.0; two coverage artifacts were produced.
- `dotnet build Xpleria.LightFrame.slnx --configuration Debug -t:Rebuild`: passed, 0 errors and 8 existing S1133 warning instances.
- `dotnet test Xpleria.LightFrame.slnx --configuration Debug --coverage`: passed 299 total, 0 failed, 0 skipped across net8.0/net10.0; two coverage artifacts were produced.
- `git diff --check` passed after the temporary mutations were restored. The direct OTLP delivery assertion covers traces only; metrics/logs collector transport and live external collector behavior remain unverified. Windows service/systemd end-to-end behavior also remains unverified.
- No CI run or package publication was used. The independent read-only audit completed 2026-10-28 and reported no blockers or logic errors; the reviewer did not build or run tests. The remaining limits listed above were recognized and are not presented as failures.

## Snapshot 9 — point 3 closeout and point 4 package/doc verification (2026-10-28)

- Point 3 was committed locally as `abb44a2` (`fix: complete modernization point 3 coverage`), not pushed. Its independent read-only audit found no blockers or logic errors; the reviewer did not build or test.
- Point 4 corrected the examples CPM policy in `docs/upgrade/10-Migration-Guide.md` and `docs/upgrade/README.md`, corrected CA1727's rule mapping without changing analyzer policy, and added shared NuGet README metadata plus package-selection guidance to root `README.md`.
- `dotnet pack Xpleria.LightFrame.slnx --configuration Release --no-restore --output C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-pack`: passed; 12 `.nupkg` and 12 `.snupkg` at `0.2.0-preview.1`.
- Inspected all 12 `.nupkg` files: each nuspec has `<readme>README.md</readme>`, each archive has a non-empty `README.md`, and no missing-readme warning appeared. Pack output also included the expected non-packable-example warning and existing S1133 diagnostics.
- An XML inventory found six example projects and no `PackageReference`; root CPM remains enabled, with no `examples/Directory.Packages.props`.
- `git diff --check` passed after the doc/config edits. No package was published and no CI run was used. Point-4 changes remain uncommitted; at that snapshot the independent audit was pending (see Snapshot 10).

## Snapshot 10 — independent point 4 audit outcome (2026-10-28)

- The independent reviewer read `git diff HEAD` and all changed files; outcome: passed, with no blockers or logic/documentation errors. The reviewer did not build, test, pack, edit, commit, push, or publish.
- The reviewer asked that `findings.md` scope the point-3 packaging limitation to its historical snapshot; that wording now records the later point-4 local pack while leaving publication unverified.
- The reviewer suggested checking the README's Topshelf obsolete labels. Verified: `Xpleria.LightFrame.Topshelf/ServiceFactory.cs:29` and `Xpleria.LightFrame.SelfHost.Topshelf/ServiceFactory.cs:19` both mark their public `ServiceFactory` entry points `[Obsolete]` and name the generic-host replacement.
- Point 4 remains uncommitted/unpushed. No package was published; pack/archive evidence is in Snapshot 9.

## Snapshot 11 — final point 4 build/test verification (2026-10-28)

- Release rebuild: `dotnet build Xpleria.LightFrame.slnx --no-restore --configuration Release -t:Rebuild` — succeeded with 0 errors and 8 existing S1133 warning instances.
- Release suite: `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage --results-directory C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-tests/release` — 299 passed, 0 failed/skipped across net8.0 and net10.0.
- Debug rebuild: `dotnet build Xpleria.LightFrame.slnx --no-restore --configuration Debug -t:Rebuild` — succeeded with 0 errors and 8 existing S1133 warning instances.
- Debug suite: `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Debug --coverage --results-directory C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-tests/debug` — 299 passed, 0 failed/skipped across net8.0 and net10.0.
- This closes point 4's pending local test evidence. Package metadata was already inspected in Snapshot 9. No package was published; point-4 changes remain uncommitted at this snapshot.

## Snapshot 12 — point 5 same-major dependency maintenance (2026-10-28)

- The current NuGet flat-container comparison inspected all 49 `PackageVersion` entries. It found 29 entries (28 package IDs) behind the latest stable version within their current major; after updating, a second comparison found 0 remaining same-major lagging pins.
- Updated groups: 12 net10 `Microsoft.Extensions.*` pins to 10.0.14; `Microsoft.AspNetCore.TestHost` net10 10.0.14 and net8 8.0.33; `JsonSchema.Net` 9.5.0; NLog.Extensions.Logging 6.2.2; Newtonsoft.Json 13.0.4; all six OpenTelemetry packages 1.20.1; SourceLink/NetAnalyzers 10.0.403; Meziantou 3.0.317; Roslynator 5.0.1; xunit.v3 4.0.2; CodeCoverage 18.12.0. Existing majors were preserved; Scrutor 6.1.0 remains.
- `dotnet restore Xpleria.LightFrame.slnx` succeeded; a direct-package resolution check confirmed the updated versions across relevant TFMs. TFM-specific nuspec groups for OpenTelemetry 1.20.1 and NLog.Extensions.Logging 6.2.2 retain compatible net8 floors.
- Release and Debug full-solution rebuilds succeeded with 0 errors and 8 existing S1133 warning instances. The checked-in MTP full-suite command in each configuration passed 299 tests, 0 failed/skipped across net8.0/net10.0. Artifacts: `C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point5-tests/{release,debug}`.
- The vulnerability scan returned no vulnerable-package entries across 19 solution projects.
- Release pack command: `dotnet pack Xpleria.LightFrame.slnx --configuration Release --no-restore --output C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point5-pack` succeeded. It emitted 12 `.nupkg` and 12 `.snupkg` at `0.2.0-preview.1`; all nupkg README metadata/content and updated NLog/OpenTelemetry dependency versions were inspected. Nothing was published.
- At this snapshot, the independent point-five read-only audit was pending; see Snapshot 13 for its later outcome. Point-5 changes remain uncommitted/unpushed.


## Snapshot 13 — independent point-five audit (2026-10-28)

- An independent reviewer inspected `git diff HEAD` and all six changed files. The read-only audit passed with no blockers, logic/documentation errors, or non-blocking suggestions.
- The reviewer confirmed the package updates stay within existing majors, net8 pins and the documented Scrutor 6.1.0 constraint remain intact, and OpenTelemetry 1.20.1 retains compatible net8 dependency floors. Scrutor 7.0.0's net8 nuspec requires 10.0.0 dependencies, supporting its exclusion.
- The reviewer did not restore, build, test, pack, edit, commit, push, or publish. The Release/Debug verification and local pack evidence above were run separately by the implementer.

## Snapshot 14 — point 5 commit and point 6 decision-gate assessment (2026-10-28)

- Point 5's six-file change was committed locally as `14aa27a` (`chore: update dependencies for modernization point 5`) after its Release/Debug suites, local pack, vulnerability scan, and independent read-only audit passed. Commit is not pushed.
- The owner then authorized modernization point 6. Inspection confirms it is a pre-release decision-gate task, not a code feature with an approved implementation shape.
- Newtonsoft boundary: the current inventory lists two alternatives but explicitly says neither is owner-approved. Core legacy public APIs and persistence still use Newtonsoft; the new Configuration package is independent.
- Format contract: the owner-approved ruling removes YAML, keeps `ConfigFileFormat` as a future extension point, and defers YAML until a real consumer needs the full lifecycle. Current source supports JSON only and has no consumer-registerable provider API; meaning of “extension point” still needs the owner's choice.
- Signing: current pipeline targets NuGet.org and is gated on `PUBLISH_ENABLED`; its external value was not inspected. Microsoft Learn says NuGet.org automatically repository-signs uploads; author signing is additional and requires registered certificate handling. The repository does not establish customer/organizational requirements. Sources: <https://learn.microsoft.com/en-us/nuget/reference/signed-packages-reference>, <https://learn.microsoft.com/en-us/nuget/create-packages/sign-a-package>.
- No point-six code, pipeline, signing, or publication changes were made. Owner choices/requirements remain pending; the independent point-six audit has not yet run.
- Point-five changes remain uncommitted and unpushed; nothing was published.
