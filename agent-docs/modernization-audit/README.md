> **Rechecks (2026-10-27):** This report records the initial audit snapshot at HEAD `55277c5`. The analyzer-policy status is superseded by [the dated warning-policy recheck](recheck-2026-10-27.md); the owner-directed point-1 remediation below supersedes the initial A-008/A-009 statuses. A-002 and A-003 have since been revalidated and remediated in the point-2 follow-up; remaining findings and verification limits are still initial-snapshot evidence and have not been revalidated here.

# Modernization audit

## Scope and method

The initial modernization audit reviewed the complete `feature/modernization` implementation against its phased claims, current source, tests, packaging and CI configuration as a read-only review; no runtime or project configuration changes were intended in that pass. The separate owner-directed remediation follow-up below implements point 1 only and records evidence alongside the initial audit artifacts.

- `findings.md` — verified defects, risks and specific locations.
- `coverage.md` — phase/subsystem coverage and verification status.
- `snapshots.md` — repository receipt and commands/results for this audit pass.

Claims in the existing `Progress-Phase-*.md` files are leads, not evidence. Findings distinguish **Verified** (reproduced by command/test), **Read** (source inspection), and **Unverified** (not demonstrated). No comparison to `main` was possible: this clone has `origin/master`, not `origin/main`.

## Initial verified state

- Branch `feature/modernization`, HEAD `55277c5` (Phase 7), 4 commits ahead of its tracking branch; working tree initially clean.
- `origin/feature/modernization` points at Phase 4 commit `371a92f`; local adds Phases 5–7.
- `dotnet build Xpleria.LightFrame.slnx -c Release -t:Rebuild`: succeeded, 0 errors; analyzer warnings remain (S1133, S2139, S4036).
- `dotnet test Xpleria.LightFrame.slnx -c Release`: passed 217/217 on a fresh rerun after the Release rebuild; the earlier before-discovery failure did not recur (cause unknown).
- The exact CI invocation, including `--coverage`: passed both TFMs (217/217) and emitted two coverage artifacts; no current test-gate defect demonstrated.
- `origin/master` is an ancestor of HEAD; local branch is 23 commits ahead of it. `git diff --check` passed at initial audit start. The audit artifacts themselves now make the working tree dirty.

## Findings from the initial audit snapshot

- **A-001 (no current issue established):** the plain test invocation initially failed before discovery but passed on fresh reruns (217/217), as did the checked-in coverage command.
- **A-002 (Medium, reproduced):** scanner skips a separately configured plugins directory when the modules root is absent.
- **A-003 (Medium, reproduced):** disabled-owner gating treats `/alpha` as matching `/alphabet`.
- **A-004:** production plugin embedded static-file mounting with a non-empty base href is not directly exercised; not proven defective.
- **A-005 (Low):** health check accepts but ignores cancellation.
- **A-006 (Low):** packages lack NuGet README metadata; fresh pack confirms warning.
- **A-007 (Low, source/documentation verified):** upgrade docs say seven warning-exempt IDs, while `Directory.Build.targets` currently lists eight.
- **A-008 (Medium, reproduced with production GenericService):** the wait for `Stopped` stays incomplete when `StopAsync` fires before `WaitForStoppedAsync` subscribes; this sequence mirrors `ServiceFactory.RunAsync`.
- **A-009 (Low, reproduced):** an explicit JSON `null` config section is treated as absent and replaced by defaults without a `.bad.json` recovery copy.
- **A-010 (Low, source/documentation verified):** docs claim example CPM is disabled, but the checked-in examples props explicitly keep CPM enabled.
- **A-011 (Low, source/documentation verified):** the migration guide associates CA1727 with ordinal templates although the analyzer docs/config say CA1727 governs named-placeholder casing.
- **A-012 (Medium, verified):** five currently clean analyzer IDs remain in `WarningsNotAsErrors`, so regressions in those rule families would not fail the build.
- **A-013 (Low, verified):** Phase 6 warning-family totals double-count repeated build-log entries; the unique current build diagnostics total 28.
- **A-014 (Low, NuGet-index verified):** same-major updates are available for current central pins, including .NET 10 servicing packages and test/tooling dependencies; vulnerability scan is clean.

At the initial audit close, the P5 follow-up found no additional confirmed defects but identified missing production-composition coverage. The earlier SPA-fallback allegation was not promoted: source review alone did not establish a disabled-module leak. The read-only docs/upgrade 00–10 mechanism/API sweep found no additional concrete contradictions beyond A-007, A-010 and A-011; historical before-state claims and live behavior were not independently revalidated. P6–P7 follow-up found no additional defect; telemetry delivery and live release paths remained unverified. The full audit was still in progress at that snapshot; current remediation status is recorded below.

The initial audit was read-only and did not modify implementation code. At that snapshot, A-002/A-003/A-008/A-009 were reproduced defects; A-012 was build-gate hardening debt. A-001's initial plain-test failure no longer reproduced. See `coverage.md` for the initial coverage matrix and `snapshots.md` for the initial commands/output.

## Owner-directed modernization follow-up — execution order (2026-10-27)

The owner requested the following order. Point 1 was completed and committed as `62e6424` (not pushed). On 2026-10-27 the owner authorized point 2, now implemented below; points 3–6 remain recommended and unauthorized. CI success is not a requirement at this time because CI is not yet properly set up; it is not a gate in this order.

1. **Lifecycle and config-data defects — completed and committed as `62e6424`.** Fix A-008 (the stop event can fire before the runner subscribes, leaving its wait incomplete), then A-009 (an explicit JSON `null` section is mistaken for an absent section and replaced without a recovery copy). Add a red-first regression test for each.
2. **Discovery and routing defects — authorized and implemented; independent audit found no blockers.** Fix A-002 (a missing modules root can skip an independently configured plugins directory), then A-003 (disabled-owner path matching confuses `/alpha` with `/alphabet`), with boundary regression tests.
3. **High-value verification gaps — after the defects.** In dependency order: test real `AssemblyLoadContext` dependency resolution; exercise startup/shutdown cancellation and host shutdown; cover multiple unbindable config owners sharing one file; test production web composition for plugin assets, owner gating, routes, SPA fallback and SignalR; directly test OTLP delivery and the two unverified instrumentation points. Resolve A-005's ignored health-check cancellation contract in this coverage pass.
4. **Low-risk documentation and package-usability cleanup.** Correct A-010/A-011's upgrade-guide claims; add package README metadata for A-006 before release.
5. **Routine dependency maintenance.** Review same-major updates in A-014 separately from defect fixes so regressions remain attributable.
6. **Pre-release decision gates.** Before a stable release, settle the Newtonsoft/core boundary and configuration-format extension contract; assess signing requirements before publication. Publishing remains deferred until authorized and release checks are complete.

Component alias/conflict semantics and legacy-key persistence/normalization remain deferred pending a concrete need and explicit contract. S1133 API removal remains deferred by owner decision; keep the APIs, `[Obsolete]` notices, and warnings visible and unsuppressed.

## Point 1 remediation status (2026-10-27)

- **A-008 — latest lifecycle remediation applied; final independent re-audit passed with no blocking defect.** The first independent audit found that subscribing early did not release `RunAsync` if `StartAsync` or `WaitForInitializationAsync` remained pending after `Stopped`. The runner now subscribes before startup and races both operations against the stop task; when stop wins it returns without blocking, observes a later fault from the unfinished operation, and detaches the handler in `finally`. `RunAsync_Completes_WhenServiceStopsDuringInitialization` is the original lost-event regression: its fixture creates a completed initialization task, raises `Stopped` before returning that task, and reproduces the event-before-subscription ordering. It timed out before the initial subscribe-before-start fix and passed afterward; it also timed out against unmodified HEAD `148d794` during the second audit follow-up, with the current source restored byte-identically. `RunAsync_Completes_WhenStoppedBeforeInitializationCompletes` specifically proves stop wins while initialization remains pending; `RunAsync_Completes_WhenStoppedBeforeStartupCompletes` proves the same during pending startup. The blocked-init test timed out before the operation/stop race was added; the startup test timed out when its race branch was temporarily removed, then passed with the source restored byte-identically. The third independent audit found that `GenericService` emitted `Stopped` before host/application shutdown completed; the fourth found pending operations that ignored cancellation could outlive disposal and release the instance lock. The latest fix defines `IService.Stopped` as a post-shutdown signal, emits it after awaited host/application shutdown, passes a run-scoped cancellation token to startup and initialization waiting, and cancels on stop. If an operation is still pending when stop wins, `RunAsync` returns promptly but transfers the service, cancellation source, and instance lock to deferred cleanup; it waits for that operation to settle before disposing or releasing the lock. This prevents use-after-dispose and same-instance overlap; if the operation never settles, the lock remains held indefinitely as the safer failure mode. `GenericServiceStopLifecycleTests` gates shutdown; `ServiceFactoryStopWaitTests` verifies token cancellation, deferred disposal, and actual lock contention while startup remains pending.
- **A-009 — fixed and verified.** `InspectSection` now distinguishes a missing property from an explicitly-null value; explicit null is unbindable and follows the section-quarantine path. `ConfigLifecycleManagerTests.EnsureValidConfigFile_ExplicitNullSection_QuarantinedAndRepaired` failed before the fix because no recovery copy existed and passes after it; it verifies the exact `.bad.json` contents, default repair, and sibling preservation.
- Debug and Release whole-solution rebuilds each succeeded with 0 errors and 8 existing S1133 warning instances. The exact checked-in MTP test form (`dotnet test Xpleria.LightFrame.slnx --no-build --configuration Release --coverage`) passed 279 tests, 0 failed, 0 skipped in both Release and Debug (net8.0: 140; net10.0: 139 in each configuration). Both test assemblies passed in both configurations.
- Independent audit rounds 1–3 found the pending-operation, test-role, and stop-completion issues; round 4 found and prompted deferred ownership for non-cooperative pending tasks, now implemented above. The original lost-event test was re-run against unmodified HEAD `148d794` with the expected timeout. Round 5 final independent re-audit found no blocker. Its sole non-blocking suggestion is that a synchronous cancellation callback could delay the stop signal; no such callback was identified in the reviewed diff. The audit was read-only; no builds, tests, or CI were run.
- CI success remains outside the acceptance gate. Point 1 was committed as `62e6424`; it was not pushed, and no package was published. Point 2 remains uncommitted and unstaged.

## Point 2 remediation status (2026-10-27)

Point 2 was authorized after point 1 was committed as `62e6424` (not pushed). A-002 and A-003 are implemented with regression tests; implementation remains uncommitted/unstaged; the independent audit passed with no blockers.

- **A-002 — independent plugin-root scan.** `AddModulesAndPlugins` now scans the configured `PluginsFolderPath` even when `ModulesFolderPath` is absent, while skipping only nested per-module enumeration. `ModuleScannerTests.AddModulesAndPlugins_MissingModulesFolder_StillScansIndependentPluginFolder` failed before the production change because the plugin DLL was not attempted, then passed after the fix on net8.0 and net10.0. The test also verifies the discovered plugin registration.
- **A-003 — segment-aware disabled-owner path matching.** Paths now match only the exact base href or a slash-delimited descendant, with trailing slashes normalized, case-insensitive comparison retained, and `/` preserved as the root owner. `WebOwnerRegistry_PathMatchingUsesSegmentsAndNormalizesTrailingSlash` and the untagged `/alphabet/asset.js` assertion in `OwnerGate_DisabledOwner404s_SiblingServes_EnableRestores` failed before the fix and passed after it on both TFMs.
- **Verification:** Release and Debug whole-solution rebuilds each succeeded with 0 errors and 8 existing S1133 warning instances; the checked-in MTP full suites passed 283/283 in each configuration, 0 failed/skipped. No CI run or package publication was used. The 2026-10-28 independent audit found no blockers. Its only non-blocking suggestion was an explicit case-variation assertion; none was added, and the production comparison remains OrdinalIgnoreCase.
