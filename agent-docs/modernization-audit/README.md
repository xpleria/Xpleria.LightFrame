> **Follow-up recheck (2026-10-27):** This report records the initial audit snapshot at HEAD `55277c5`. The analyzer-policy status has since changed; see [the dated recheck](recheck-2026-10-27.md). It supersedes the current analyzer-exemption and warning-count statements in A-007, A-012, and A-013; their original findings remain historical snapshot evidence. Other findings and verification limits below have not been revalidated by this limited recheck.

# Modernization audit

## Scope and method

Audit the complete `feature/modernization` implementation against its phased claims, current source, tests, packaging and CI configuration. This is a review only: no runtime or project configuration changes are intended. Findings are added incrementally; this index links the audit artifacts.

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

## Current audit findings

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

The P5 follow-up found no additional confirmed defects but identified missing production-composition coverage. The earlier SPA-fallback allegation was not promoted: source review alone did not establish a disabled-module leak. The read-only docs/upgrade 00–10 mechanism/API sweep found no additional concrete contradictions beyond A-007, A-010 and A-011; historical before-state claims and live behavior were not independently revalidated. P6–P7 follow-up found no additional defect; telemetry delivery and live release paths remain unverified. Full audit remains in progress, particularly Windows host behavior, integrated web composition, OTLP transport and publish flow.

The audit does not modify implementation code or recommend merging yet. A-002/A-003/A-008 are reproduced defects; A-012 is build-gate hardening debt. A-001's initial plain-test failure no longer reproduces. See `coverage.md` for remaining scope and `snapshots.md` for commands/output.
