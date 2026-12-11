# Findings — modernization audit

Findings are append-only within this audit. Severity: **Blocker** prevents reliable build/test/release; **High** risks core behavior or promised functionality; **Medium** material gap/compatibility risk; **Low** limited scope. Status distinguishes verified defects from open verification items.

## Gate / CI

### A-001 — Initial plain `dotnet test` failure was not reproduced on rerun

> **Correction (2026-10-19, rerun).** The initial no-coverage command failed before discovery. After a fresh Release rebuild, `dotnet test Xpleria.LightFrame.slnx -c Release` passed 217/217, and the same invocation with `--no-build` also passed 217/217. The cause of the earlier failure is undetermined; it is not a current reproducible gate failure. The exact checked-in CI command with `--coverage` also passes and emits coverage artifacts.

- **Severity:** None; no current test-gate failure demonstrated.
- **Status:** Initial failure superseded by successful reruns; no defect established.
- **Evidence:** Fresh runs on SDK 10.0.400: `dotnet test Xpleria.LightFrame.slnx -c Release` → 217 passed; `dotnet test Xpleria.LightFrame.slnx --no-build -c Release` → 217 passed. The exact CI command `dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage` was rerun after the rebuild and passed 217/217, emitting two `.coverage` files under `TestResults/`.
- **Action:** None. Keep both plain and pipeline command results distinct in future test snapshots.

## Scanner / hosting


### A-002 — Explicit plugin directory is skipped when module root is missing

- **Severity:** Medium
- **Initial status (historical):** Reproduced by an isolated scratch probe; no production source had changed at that snapshot.
- **Evidence:** Probe configured `ModulesFolderPath` to a nonexistent path and `PluginsFolderPath` to a separate existing folder containing `Probe.dll`, then called the production scanner with a recording `IAssemblySource`. Output: `A002 independent plugin path attempted=False`. The early return precedes the separate plugin path scan; see `DefaultConfiguration.cs:229–241`.
- **Impact:** Plugins in a separately configured directory are silently undiscovered in this configuration.
- **Initial action:** Avoid returning before the independent plugin scan; add a regression case with nonexistent module root and existing plugin root.
- **Resolution (2026-10-27, point 2):** The configured plugin root is scanned independently of the modules root. `ModuleScannerTests.AddModulesAndPlugins_MissingModulesFolder_StillScansIndependentPluginFolder` failed before the fix because the plugin DLL was not attempted, then passed on net8.0/net10.0 and verified the plugin registration. Full Release/Debug rebuilds succeeded (0 errors; 8 existing S1133 warning instances); full suites passed 283/283 in each configuration.

## Web ownership / routing

### A-003 — Disabled-owner path check treats any string prefix as a path match

- **Severity:** Medium
- **Initial status (historical):** Reproduced by an isolated scratch probe; no production source had changed at that snapshot.
- **Evidence:** Registered disabled owner `alpha` at `/alpha` and queried the production registry. Output: `A003 /alphabet/asset.js disabled=True` and `A003 /alpha/asset.js disabled=True`; the sibling path is a false positive caused by plain `StartsWith`. The middleware delegates metadata-free requests to this check (`WebOwnerGateMiddleware.cs:45–49`).
- **Impact:** Disabling one plugin can return 404 for unrelated routes/assets whose first path segment merely begins with the plugin prefix.
- **Initial action:** Match exact base path or a slash-delimited descendant (normalizing trailing slash consistently); add `/alpha` versus `/alphabet` tests.
- **Resolution (2026-10-27, point 2):** `IsPathDisabled` now matches exact paths or slash-delimited descendants, normalizes trailing slashes, preserves ordinal-ignore-case matching, and treats `/` as root. `WebOwnerRegistry_PathMatchingUsesSegmentsAndNormalizesTrailingSlash` and the untagged `/alphabet/asset.js` middleware assertion failed before the fix and passed afterward on net8.0/net10.0. Full Release/Debug rebuilds succeeded (0 errors; 8 existing S1133 warning instances); full suites passed 283/283 in each configuration. The independent read-only audit on 2026-10-28 found no blocker; its only non-blocking suggestion was an explicit case-variation assertion, which was not added because the implementation retains OrdinalIgnoreCase.

### A-004 — Production plugin embedded-asset mounting has no direct coverage for non-empty base href

- **Severity:** Low (coverage gap; no behavior failure demonstrated)
- **Status:** Unverified.
- **Evidence:** `WebModule\`2.cs:112–133` registers each plugin's owner at `plugin.WebSettings.GetBaseHref()` and mounts its embedded `WebRoot` with that value as `StaticFileOptions.RequestPath`. The separate physical host `WebRoot` mount uses an empty request path (`:136–144`). No test found requests an embedded plugin asset through the real `ConfigureAppInternal` production path under a non-empty base href; `WebPipelineTests` assembles the gate and SPA fallback separately. This is a missing integration assertion, not a demonstrated routing defect.
- **Action:** Exercise a real `IWebPlugin` with an embedded asset and non-empty base href through `WebModule.ConfigureAppInternal`, then request the full prefixed asset URL.

### Review note — SPA fallback claim not accepted as a defect

The delegated review alleged that a disabled *module* can leak its SPA fallback. Source inspection does not establish that: `WebModule.ConfigureAppInternal` registers its own module owner with an always-true probe (`WebModule\`2.cs:116–118`), while the owner registry's dynamic disabled state is supplied for plugins. The fallback endpoint has no owner metadata (`:180–184`), but the disabled-plugin prefix check still applies to requests under a plugin base href. I am not promoting the claim without a concrete failing request scenario.

## Health-check contract

### A-005 — Health-check cancellation token is ignored

- **Severity:** Low
- **Status:** Source-verified; practical impact limited by current synchronous implementation.
- **Evidence:** `src/Xpleria.LightFrame.Observability/LightFrameHealthCheck.cs:56–62` accepts `cancellationToken` but enumerates modules/plugins and computes status without checking it. Current operation is synchronous and returns a completed task, so this is a cancellation-contract gap, not an observed hang.
- **Action:** Consider returning a canceled task when the token is already canceled, or document why this quick synchronous check intentionally ignores cancellation; add a contract test if changed.

## Packaging / dependencies

### A-006 — Shipping packages omit package README metadata

- **Severity:** Low (package usability / metadata quality)
- **Status:** Resolved by point 4; verified in an isolated Release pack on 2026-10-28.
- **Evidence:** `Directory.Build.targets` sets `PackageReadmeFile=README.md` for packable projects and includes the root `README.md` at package root. `dotnet pack Xpleria.LightFrame.slnx --configuration Release --no-restore --output C:/Users/illus/AppData/Local/hermes/cache/scratch/lightframe-point4-pack` produced 12 `.nupkg` and 12 `.snupkg`, all version `0.2.0-preview.1`. Inspection confirmed each nuspec has `<readme>README.md</readme>` and each archive contains a non-empty `README.md`; no missing-readme warning appeared. The expected non-packable-example warning and existing S1133 diagnostics remain.
- **Resolution:** Shared package README metadata is configured and verified. Packages were not published.

### Package gate observations

- The fresh isolated pack output contained 12 shipping packages and 12 symbol packages, each with the same git-derived version. Every package had a nuspec; no nuspec listed `Microsoft.CodeAnalysis.NetAnalyzers`; all 12 symbol packages contained PDBs.
- A plain pack also emits an expected warning for the non-packable example project. The isolated `-o` run avoids conflating pre-existing local `0.1.0` package files with this pack's output.
- `dotnet list package --outdated --include-transitive` reports available updates (including .NET 10 packages `10.0.12 → 10.0.13`, analyzer/source-link patch updates, xUnit 4.0.1 → 4.0.2, and OTel 1.19.x → 1.20.0). No security advisories were reported by the separate vulnerability scan. Renovate is configured to surface routine updates; review actual update PRs for compatibility rather than treating `--outdated` as a vulnerability.

## Cross-cutting documentation

### A-007 — Upgrade documentation understates the warning-exemption count

- **Severity:** Low (documentation accuracy; no demonstrated build/test effect)
- **Status:** Read/source-verified.
- **Evidence:** `Directory.Build.targets:27` currently lists eight `WarningsNotAsErrors` IDs: MA0009, MA0134, S1133, S1699, S2139, S3881, S4036, and S6444. `agent-docs/Progress-Phase-0.md:100–102`, `docs/upgrade/00-Foundation.md:281`, and `docs/upgrade/10-Migration-Guide.md:150,422` describe these as seven. The `NoWarn` list contains 37 IDs, matching the documented count. This is a stale count, not a finding about the gate behavior.
- **Action:** Reconcile the count in the frozen target/migration docs if their snapshot-maintenance rules permit; otherwise note it for the next doc correction pass.

### A-010 — Examples policy doc claims CPM is disabled, but the build props keep it enabled

- **Severity:** Low (policy documentation drift; current examples have no package references)
- **Status:** Resolved by point 4; verified against current source and docs.
- **Evidence:** `examples/Directory.Build.props` does not import the root build props and sets `IsPackable=false`; it does not disable CPM. Root `Directory.Packages.props:4` enables `ManagePackageVersionsCentrally=true`; there is no `examples/Directory.Packages.props`, and an XML inventory found no `PackageReference` in the six current example projects. `docs/upgrade/10-Migration-Guide.md:90–97` now states that examples are outside the shared build-props chain while CPM remains enabled, and `docs/upgrade/README.md:336` no longer says the examples props disable CPM. No build-props policy was changed.
- **Resolution:** Corrected the migration guide and its round-12 response record; no current restore failure was found or implied.

### A-011 — Migration guide incorrectly ties ordinal log templates to CA1727

- **Severity:** Low (analyzer-policy documentation; no current gate failure demonstrated)
- **Status:** Resolved by point 4; documentation/source alignment verified.
- **Evidence:** `docs/upgrade/10-Migration-Guide.md:285–289` now maps CA2254 to constant templates, CA2017 to template/argument count, CA1727 to PascalCase named placeholders, and CA1848 to `LoggerMessage` delegates. It explicitly states that CA1727 does not flag ordinal placeholders, matching `.editorconfig:231–245` and `docs/upgrade/04-Logging.md:88–94`.
- **Resolution:** Corrected the migration-guide mapping; analyzer severities and policy were unchanged.

### A-012 — Clean analyzer exemptions remain in `WarningsNotAsErrors`

- **Severity:** Medium (weakens regression gate for already-clean rule families)
- **Status:** Verified by fresh Release rebuild and progress-doc/source comparison.
- **Evidence:** `Directory.Build.targets:27` still lists `MA0134`, `S1699`, `S3881`, `MA0009`, and `S6444` in `WarningsNotAsErrors`. The rule-specific progress notes say MA0134/S3881 were fixed and S1699 handled in P2 (`Progress-Phase-2.md:75–79`); MA0009/S6444 findings were cleared in P4 (`Progress-Phase-4.md:106–108`). The fresh `dotnet build Xpleria.LightFrame.slnx -c Release -t:Rebuild` succeeded with 28 diagnostics, only S1133/S2139/S4036; none of those five IDs were present. `Directory.Build.targets:12` says to remove each exemption after its findings are fixed. Leaving them configured means a future regression in these clean rules will print as a warning rather than fail the warnings-as-errors gate.
- **Action:** Remove the five resolved IDs from `WarningsNotAsErrors` and rerun the Release rebuild; retain exemptions only for families with active findings and an explicit open rationale.

### A-013 — Phase 6 warning-family counts double-count build-log repeats

- **Severity:** Low (verification-record accuracy; no build-gate effect)
- **Status:** Verified by parsing the fresh Release rebuild output.
- **Evidence:** `Progress-Phase-6.md:143–144` reports S1133=16, S2139=32, S4036=8 “across both TFM legs,” summing to 56. The rebuild summary reports 28 warnings. Parsing unique `(source location, TFM)` diagnostic instances gives S1133=8, S2139=16, S4036=4 (28 total); the log contains each warning once during build and once again in its final summary, explaining the 2× figures. The family totals in the progress doc are duplicated log occurrences, not unique diagnostics.
- **Action:** Clarify the progress-doc counts as unique diagnostics per TFM/whole solution, or label the duplicated raw-log count explicitly.

### A-014 — Current package pins have same-major stable updates available

- **Severity:** Low (dependency freshness; no advisory or compatibility failure demonstrated)
- **Status:** Resolved by owner-authorized point 5 on 2026-10-28; the original candidate list below is the pre-upgrade snapshot. See the dated follow-up and Snapshot 12 for current pins and verification.
- **Evidence:** At the point-four snapshot before point five, a same-major comparison of each `<PackageVersion>` in `Directory.Packages.props` found: the net10 `Microsoft.Extensions.*` packages and `Microsoft.AspNetCore.TestHost` at `10.0.12` have `10.0.13` available; net8 `Microsoft.AspNetCore.TestHost` is `8.0.2` while `8.0.32` is current; `NLog.Extensions.Logging` `6.0.0→6.2.2`; `Newtonsoft.Json` `13.0.3→13.0.4`; OpenTelemetry core/exporter/hosting `1.19.1→1.20.0` and instrumentation packages `1.19.0→1.20.0`; SourceLink and NetAnalyzers `10.0.400→10.0.402`; Meziantou `3.0.290→3.0.312`; Roslynator `5.0.0→5.0.1`; xunit.v3 `4.0.1→4.0.2`; and MTP CodeCoverage `18.11.0→18.12.0`. The vulnerability scan reported no vulnerable packages. Scrutor `6.1.0` remains current within major 6; 7.0.0 is a major update intentionally avoided because of the documented net8 dependency floor.
- **Action:** Completed in point 5: 29 central package pins across 28 IDs were updated to the current stable release within their existing major; no major-version upgrades were applied. Compatibility verification and current version inventory are in the point-five follow-up below.

## Open findings and verification items

### A-008 — Service stop notification is lost if it fires before the waiter subscribes

- **Severity:** Medium (lifecycle hang risk)
- **Status:** Reproduced using production `GenericService<TApplication>` and the production private waiter.
- **Evidence:** `ServiceFactory.RunAsync` awaits `service.StartAsync` and `service.WaitForInitializationAsync` before calling `WaitForStoppedAsync` (`src/Xpleria.LightFrame/ServiceFactory.cs:63–70`). The waiter subscribes only after constructing its TCS at lines 142–154. `GenericService` raises `Stopped` from `StopAsync` and on host stop (`src/Xpleria.LightFrame/GenericService`1.cs:144–155, 455–488). In a scratch probe, `GenericService<EmptyProbeApplication>.StartAsync` completed, then `StopAsync` fired, then `WaitForInitializationAsync` completed; invoking the production waiter afterward yielded `A008 actual GenericService waiter completed after StopAsync=False`. This is the same order as the runner, and the wait remains incomplete.
- **Action:** Add a deterministic regression case and make stop observation race-safe (for example, subscribe before start or await a durable host-stopped task).

### A-009 — Explicit JSON `null` section is treated as absent instead of quarantined

- **Severity:** Low (corrupt-section preservation/diagnostics; defaults are restored)
- **Status:** Reproduced by isolated scratch probe; no production source changed.
- **Evidence:** `ConfigLifecycleManager.InspectSection` checks `document[owner.SectionName] is null` and returns `Absent` (`src/Xpleria.LightFrame.Configuration/ConfigLifecycleManager.cs:259–275`). A file containing `{"probe":null}` was passed to production `EnsureValidConfigFile`; output was `A009 explicit-null quarantined=False` and file contents became default settings. The configured `.bad.json` backup was not created, despite the lifecycle contract defining absence as “not in the file” and unbindable present sections as quarantined.
- **Impact:** Explicit malformed/null settings are silently reset without preserving the original file as a recovery artifact. No non-null values were lost in the probe.
- **Action:** Distinguish missing property from explicit null (e.g., property-presence check) and add a regression test for the intended quarantine behavior.

- No live pipeline run or publish was performed. Publishing is intentionally gated and not yet exercised.
- At the initial audit snapshot, OTLP transport delivery and two of four instrumentation emission points remained unverified by direct tests, as noted in `Progress-Phase-6.md`; point 3 adds the bounded trace/web/bootstrap evidence below.
- Windows service/systemd installation and shutdown behavior were not exercised end-to-end at the initial audit snapshot. `ApplicationHostedService` passes cancellation tokens to `InitAsync`/`ShutdownAsync` (`src/Xpleria.LightFrame/ServiceHosting/ApplicationHostedService.cs:40–52`), but the readiness test's `BlockingApplication` fixture ignored both tokens (`test/Xpleria.LightFrame.Tests/Fixtures/BlockingApplication.cs:52–63`); the point-3 follow-up below adds direct host-token cancellation tests but does not exercise platform-specific installation/shutdown.
- A Windows CI leg is absent; Windows/service-specific behavior is not covered by the Linux Bitbucket pipeline.
- Full dependency-resolution coverage gap: `ModuleLoadContext_ProbesDependenciesFolder` tests `ProbeFolder` directly, not a dependency requested by an entry assembly through the protected `Load` chain; the test’s own remarks say this cannot be driven end-to-end without an unloaded compiled fixture (`test/Xpleria.LightFrame.Tests/AssemblyLoadContextTests.cs:114–143`). The filtered test passes 2/2 across net8/net10, but does not close that gap.
- Configuration repair coverage does not exercise multiple unbindable owners sharing one file (`ConfigLifecycleManagerTests.cs:89–104, 130–141`). The explicit-null case is separately reproduced as A-009.
- P5 integration coverage: `WebPipelineTests.cs:43–71, 79–98` assembles gate/fallback behavior separately; no test exercises `WebModule.ConfigureAppInternal` end-to-end for static assets beneath a non-empty base href or jointly verifies production owner tagging/gating across routes, assets, SPA fallback, and SignalR. SignalR serializer/payload tests do not cover production hub negotiate/connect. `WebPipelineTests` targeted run passed 8/8 across net8/net10; passing these unit tests does not close the composition gaps.

## Remediation follow-up — authorized point 1 (2026-10-27)

### A-008 — initial fix; later audit found a remaining path

The initial point-1 patch attached a `Stopped` handler before invoking `StartAsync` and captured completion in a `TaskCompletionSource`. The regression test emitted `Stopped` during `WaitForInitializationAsync`, reproducing the previously lost-notification ordering; it failed before that patch with `TimeoutException` and passed after it on net8.0/net10.0. This first fix covered the lost-event ordering but did not prove that `RunAsync` exits when startup or initialization remains pending after stop; the first independent audit found that gap, and the follow-up below records its resolution.

### A-009 — fixed with regression evidence

`ConfigLifecycleManager.InspectSection` now uses `JsonObject.TryGetPropertyValue`: a missing property remains `Absent`, while a present property whose JSON value is `null` is `Unbindable`. The existing section-repair path therefore preserves the source as `.bad.json` and restores defaults without replacing sibling values. `EnsureValidConfigFile_ExplicitNullSection_QuarantinedAndRepaired` failed before the fix because the recovery file was absent and passed after the fix; the full suite also passes in Debug and Release.

The complete verification commands and observed totals are recorded in `snapshots.md`. At the point-1 snapshot, A-002/A-003 and the remaining verification gaps were still open; A-008/A-009 were the only closures in that update. A-002/A-003 were subsequently resolved in the point-2 follow-up below.

## Independent audit follow-up — A-008 early stop during pending operations (2026-10-27)

The first independent audit found a remaining lifecycle path: the initial remediation subscribed before startup, but still awaited `StartAsync` and `WaitForInitializationAsync` unconditionally. If either operation remained pending after `Stopped`, `RunAsync` could still hang. The source now races both tasks against the stop notification. When stop wins, the wrapper returns and observes any later fault from the unfinished operation; the subscription remains protected by `finally`.

`RunAsync_Completes_WhenStoppedBeforeInitializationCompletes` failed before the operation/stop race was added (timeout). `RunAsync_Completes_WhenStoppedBeforeStartupCompletes` passed with the implementation; when the start-race branch was temporarily replaced by a direct await, it timed out. The temporary source edit was restored byte-identically before the final full build/test run. A-009 remains fixed as recorded above. Status at this follow-up snapshot: A-008's startup/init paths are fixed and regression-tested; round 2 found an evidence-labeling issue, now corrected; the final independent audit was then pending. Later lifecycle/ownership reviews and their final outcome are recorded below.

## Independent audit round 2 — A-008 regression-test roles (2026-10-27)

The second independent reviewer reported that A-008 and A-009 appear resolved in source, but identified one blocker in the regression-test evidence: the README had described the pending-initialization test as the original lost-event regression, obscuring which test proved which behavior. The original regression is `RunAsync_Completes_WhenServiceStopsDuringInitialization`; its fixture now constructs an already-completed initialization task, raises `Stopped`, and then returns that task. The separate `RunAsync_Completes_WhenStoppedBeforeInitializationCompletes` and `RunAsync_Completes_WhenStoppedBeforeStartupCompletes` tests pin stop while the corresponding operation remains pending.

To verify the original regression still detects the lost-event defect, the test was run against unmodified HEAD `148d794`; it failed with the expected `TimeoutException` (1 failed, 0 passed). The current `ServiceFactory.cs` was restored byte-identically afterward. README and coverage wording now distinguish all three tests. The round-2 Release/Debug rebuilds and MTP runs are recorded in Snapshot 4; each configuration passed 277/277 with 0 failed/skipped. Final independent re-audit pending at that snapshot.

## Independent audit round 3 — stop completion and service ownership (2026-10-27)

The third independent audit found that `GenericService.StopAsync` raised `Stopped` before awaiting host/application shutdown. Because `ServiceFactory.RunAsync` treats `Stopped` as terminal, this could dispose the runner's wait and release the single-instance lock before shutdown cleanup finished. The reviewer also noted that `RunAsync` did not cancel pending `StartAsync`/initialization work or dispose an `IDisposable` service.

The latest remediation now documents `IService.Stopped` as a post-shutdown notification, raises it after `GenericService` awaits host/application shutdown, passes one run-scoped cancellation token to startup and initialization waiting and cancels it on stop, and disposes an `IDisposable` service in `finally`. New assertions cover cancellation/disposal during pending startup and initialization; `GenericServiceStopLifecycleTests` blocks application shutdown and checks that `Stopped` is not raised until shutdown is released. Focused Release net10.0 tests passed 4/4.

Round-3 snapshot verification: Release and Debug whole-solution rebuilds each passed with 0 errors and 8 existing S1133 warning instances. The checked-in MTP Release and Debug runs each passed 279/279 (net8.0 140, net10.0 139), 0 failed/skipped. At that snapshot, CI success was not a gate, no package had been published, points 2–6 remained unauthorized, and final independent re-audit was pending; rounds 4–5 below supersede that status.

## Independent audit round 4 — preserve ownership while operations remain pending (2026-10-27)

The fourth reviewer found that prompt return on stop could still dispose a service and release its single-instance lock while `StartAsync` or initialization ignored cancellation and continued. That risks use-after-dispose and a second run overlapping the unfinished operation.

The latest change transfers ownership of the still-pending operation, service, run cancellation source, and instance lock to deferred cleanup. `RunAsync` still completes promptly on stop; the continuation awaits the outstanding operation, observes its fault, then disposes the service and releases the lock. The lock therefore remains held until cleanup finishes; if an operation never settles, it remains held indefinitely rather than allowing overlap. Pending-init and pending-start tests assert the service remains undisposed until the gated operation settles; the startup test uses the real single-instance lock and verifies a second same-instance start is suppressed.

This behavior is a deliberate safety tradeoff, not a guarantee that non-cooperative operations will terminate. Latest focused Release/net10.0 lifecycle and ServiceFactory tests passed 4/4. After deferred ownership was added, Release and Debug whole-solution rebuilds each passed with 0 errors and 8 existing S1133 warning instances; MTP suites each passed 279/279, 0 failed/skipped (net8.0 140; net10.0 139). Round 5 final independent read-only audit found no blocking defect in A-008/A-009. It noted one non-blocking risk: HandleStopped calls CancellationTokenSource.Cancel() synchronously before signaling stop, so a blocking cancellation callback could delay RunAsync completion. No such callback was identified in the reviewed diff; the reviewer made no changes and ran no builds, tests, or CI. No code change was made for this suggestion. CI is not a gate; point 2 was subsequently authorized, while points 3–6 remain recommended and unauthorized at that snapshot; no package was published.

## Point 3 remediation follow-up (2026-10-28)

The point-3 follow-up closes the named coverage gaps without claiming coverage beyond the exercised paths:

- **A-004 — production embedded-asset/web composition gap: closed as a coverage item; no behavior defect demonstrated.** `ProductionWebCompositionTests.ConfigureAppInternal_ComposesPluginAssetsRoutesFallbackAndSignalR` runs the production `WebModule.ConfigureAppInternal` path with a real embedded plugin asset under a non-empty base href, MVC route, SPA fallback, owner-gated assets/routes/fallback/SignalR negotiate, and a WebSocket SignalR handshake. Disabling the plugin returns 404 for its paths; re-enabling restores the asset. Temporarily bypassing the production owner gate made the disabled-asset assertion fail (200 instead of 404); restored production code passed.
- **A-005 — health-check cancellation token ignored: fixed and regression-tested.** `LightFrameHealthCheck.CheckHealthAsync` now returns `Task.FromCanceled<HealthCheckResult>(cancellationToken)` when the token is already canceled, before resolving modules/plugins. `HealthCheck_PreCanceledToken_ReturnsCanceledTaskWithoutEnumeration` verifies both cancellation and no service resolution. This intentionally addresses pre-cancellation; the check remains synchronous once started.
- **ALC dependency-chain gap: closed for dependency probing.** The new compiled fixture test invokes a dependency through an entry assembly loaded by `DefaultAssemblySource`; the dependency is found in the module `Dependencies` folder through the real `ModuleLoadContext.Load` chain and shares the entry assembly's non-default context. A temporary resolver mutation made the test fail; restored code passed.
- **Other high-value regressions:** host-linked initialization/shutdown cancellation; simultaneous unbindable-owner repair in a shared file; direct trace OTLP/HTTP protobuf delivery to a local collector; and the web pipeline and bootstrap-logger instrumentation emissions. Negative mutation checks for the web counter, bootstrap activity and OTLP exporter all failed at their intended assertions/wait boundary, then passed after restoration.

The direct OTLP collector test exercises traces only; it does not establish metrics/logs transport. Windows service/systemd behavior and live external collector delivery remain unverified. At the point-3 snapshot, package-readme metadata had not yet been added; point 4 subsequently verified local packaging with the Release pack (A-006), while package publication remains unverified and deferred. The initial open-items list above is historical at its original audit snapshot; point-3 follow-up supersedes only the gaps named above. Release/Debug full-solution rebuilds passed with 0 errors and 8 existing S1133 warning instances; checked-in MTP suites passed 299 total in each configuration, 0 failed/skipped across net8.0/net10.0. Independent read-only audit completed 2026-10-28; no blockers or logic errors were reported, and the reviewer did not build or run tests.

## Point 4 independent audit outcome (2026-10-28)

The independent read-only reviewer inspected `git diff HEAD` and all changed files; no blockers or logic/documentation errors were found. The reviewer did not build, test, pack, or change the worktree. Its two non-blocking notes were addressed: the point-3 packaging limitation is scoped to its historical snapshot with point-4 local pack evidence, and the package README's Topshelf obsolescence labels were checked against both public `[Obsolete]` `ServiceFactory` entry points. At the audit snapshot, point-4 changes were uncommitted/unpushed; no package was published.

## Point 4 final build/test verification (2026-10-28)

After the independent read-only audit, Release and Debug full-solution rebuilds each passed with 0 errors and 8 existing S1133 warning instances. The checked-in MTP full-suite invocation passed 299 tests per configuration, 0 failed/skipped across net8.0 and net10.0. Commands and result-artifact paths are recorded in `Progress-Phase-7.md` and Snapshot 11. This closes point 4's pending local test evidence; no package was published.

## Point 5 follow-up — A-014 same-major dependency maintenance (2026-10-28)

The point-4 A-014 candidate list was a pre-upgrade snapshot and several of its target versions had already been superseded. Point 5 used current stable versions from NuGet flat-container indexes, preserving every package's existing major. It updated 29 `PackageVersion` entries across 28 IDs (all 49 central entries were rechecked afterward; 0 same-major lagging pins remain). The final version groups and exact commands/results are recorded in Snapshot 12 and `agent-docs/modernization-audit/README.md`.

`dotnet restore` succeeded; the resolved direct versions were checked across TFMs. Release/Debug rebuilds each passed with 0 errors and 8 existing S1133 warnings; both MTP full suites passed 299/299 with 0 failed/skipped. NuGet's vulnerability query returned no vulnerable-package entries across 19 projects. A local Release pack emitted 12 nupkg and 12 snupkg packages; README metadata and updated NLog/OpenTelemetry nuspec versions were inspected. No package was published. Scrutor 6.1.0 was retained; Scrutor 7.x remains excluded as a major upgrade with the documented net8 dependency floor risk. The independent read-only point-five audit completed 2026-10-28 and passed with no blockers, logic/documentation errors, or non-blocking suggestions. The reviewer inspected `git diff HEAD` and all six changed files, and did not restore, build, test, pack, edit, commit, push, or publish.
