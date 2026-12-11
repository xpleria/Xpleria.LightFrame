# Stage 1–3 implementation — 2026-12-04

On 2026-12-04 the owner said to "apply your recommendations and implement until stage 3 autonomously". Decisions D1–D5 are in `Owner-Decisions-2026-12-04.md`. Stage 4 (merge to `master`, release branch, tag, publish) was **not** done.

## Delivered (branch `feature/modernization`)

| Commit | Stage | What |
|---|---|---|
| `c8a86dc` | 1 | Point-6 assessment notes and agent collaboration rules committed. |
| `610b817` | 1 | Same-major dependency updates: Microsoft.Extensions 10.0.15, TestHost 8.0.34, xunit.v3 4.0.3, JsonSchema.Net 9.7.1, analyzer and logging patches. **OpenTelemetry held at 1.20.1**: 1.21.0 has no net8.0 dependency group, so net8 consumers would get Microsoft.Extensions 11 floors. |
| `aee43ed` | 2 | **D1**: the legacy Newtonsoft config model moved to the new `Xpleria.LightFrame.NewtonsoftJson` package through the `IConfigStoreSerializer` seam. Core, Abstractions and Configuration have no Newtonsoft dependency (verified in the packed nuspecs). An undeclared serializer fails start-up with guidance. Constants file reading moved to System.Text.Json with the old tolerance. |
| `0b4317f` | 2 | `SettingsUpdated` sends a `SettingsSnapshot` with values from both config systems. It used to send `IJsonConfig` serialized by interface members, i.e. `{ schema }` only, and it would have sent `null` after D1. |
| `db682d3` | 1 | Stale docs labelled historical (`lifecycle-hooks-analysis.md`, `LightFrame-CurrentState-Reference.md`). Phase 5's "no TS client" note corrected. |
| `37b953c` | 3 | Public API baseline: PublicApiAnalyzers on all 13 packable projects. 874 lines, all in Unshipped. An unrecorded API change fails the Release build. Checked by adding a probe public type: RS0016 error. |
| `e195ede` | 3 | **Defect found and fixed**: over OTLP/HTTP every signal went to the one configured URL. With a base endpoint, all three signals went to `/`. With a `/v1/traces` endpoint, metrics and logs went to `/v1/traces`. A collector rejects both, so metrics and log export never worked over HTTP. New end-to-end test: traces, metrics and logs each arrive on their own `/v1/*` path. It failed before the fix (`Paths received: /`). |
| `8e19f4c` | 3 | Service smoke harness (`tools/service-smoke`) with systemd and Windows-service procedures. **Not run** (see Open). |
| `00f1181` | 2 | **D5**: TypeScript client maintained. Build script, barrel, typed hub contract, wire-contract tests against the STJ shapes. Lockfile on the public registry. |
| `7cdf64e` | 2 | CI: TypeScript client step (typecheck, test, build) in every pipeline. |
| `e7ed676` | 3 | **Defect found and fixed**: `AddWindowsService()`/`AddSystemd()` were referenced and documented as registered since Phase 2, but never called. Now called on every host. **Defect fixed**: the single-instance lock was named after the framework assembly, so two different LightFrame apps on one machine blocked each other. It is now named after the entry assembly. |
| `e4513ad` | 3 | Generic Host example on `IComponentConfig` (`examples/GenericHost`). `docs/consumers/getting-started.md`. Smoke harness added to the solution, so CI compiles it. |
| `4fab48c` | 3 | `examples/App` registers the legacy serializer (D1's guardrail stopped it, as designed). Live-hub test checks the snapshot shape. |
| `95681bf` | 3 | **CI defect found and fixed** (first clean-clone Linux run): a Release solution build compiled the ALC fixtures only in Debug, so the test project's fixture copy failed (MSB3030). Local builds hid it with stale `bin/Release` output. The fixtures are now solution projects. |
| `9472bb7` | 3 | Two Windows-only test assumptions: a `\` path separator, and a 2.5 s config-reload budget (Linux needed 4–9 s; now 20 s). |
| `e50a302` | 3 | **CI defect found and fixed**: the pipeline installed only the .NET 8 base runtime, so the net8.0 test assembly could not start ("Zero tests ran", error exit). It now also installs the ASP.NET Core 8 runtime. |

## Verification (run by the implementer, 2026-12-04)

- Release and Debug whole-solution rebuilds: 0 errors. The 8 warnings are the retained S1133 deprecations.
- Test suite: 323 passed, 0 failed (net8.0 + net10.0). It was 299 before. New tests: legacy-store boundary (5), constants reader (2), settings snapshot (4), OTLP all-signals (1), each on both TFMs.
- `dotnet pack`: 13 packages. Only `Xpleria.LightFrame.NewtonsoftJson` depends on Newtonsoft.Json.
- TS client: `npm ci`, typecheck, 27 unit tests and the build all pass. Live run against the real framework (`examples/App`, SignalR on `localhost:8400`): 6/6 integration tests pass, and the raw `SettingsUpdated` was `{"list":{}}` (that app has no user-editable settings).
- **CI-equivalent run** (owner-approved, 2026-12-04): the `Build and test` script, extracted from `bitbucket-pipelines.yml`, was run in `mcr.microsoft.com/dotnet/sdk:10.0` on a clean clone of `e50a302`. It exited 0 with 323/323 tests passing. The `TypeScript client` step passed in `node:22`. Bitbucket itself has not run any of this: pipelines #51–#56 are halted with `allowance_exceeded` (no build minutes left), including #56 for `e64a682`.
- **systemd, verified** (owner-approved, 2026-12-04): the harness was published self-contained for linux-x64 and run in `jrei/systemd-ubuntu:24.04` (systemd as PID 1) as a `Type=notify` unit.
  - `systemctl start` returned in 0.4 s with the unit `active (running)`.
  - `systemctl stop` gave `Result=success` and `ExecMainStatus=0`.
  - The journal showed `SMOKE: initialized`, `shutdown complete` and `process exiting`.
  - Control run from `8e19f4c` (before `AddSystemd()`): `start` timed out after 15 s, with `Result=timeout`. This confirms the defect fixed in `e7ed676`.
- **Windows service, verified** (owner-approved, elevated, 2026-12-04): the harness was published self-contained for win-x64 and installed with `sc.exe` as LocalSystem.
  - `RUNNING` after 2.4 s. `STOPPED` 1.5 s after `sc stop`, with `WIN32_EXIT_CODE 0`.
  - The markers `initialized`, `shutdown complete` and `process exiting` were all written.
  - Application log: "Service started successfully" and "Service stopped successfully".
  - Control run from `8e19f4c` (before `AddWindowsService()`): error 1053, SCM 7009 (30 s connect timeout), and no markers. This confirms the defect fixed in `e7ed676`.
- `examples/GenericHost`: run with `--run-for=3`. It read its settings, logged the greeting, shut its module and component down, and exited with 0.

## Open (scope facts, not done)

1. Service-manager hosting is verified on both systemd and Windows SCM (see above). This item is closed.
2. **Bitbucket build minutes are exhausted.** All pipelines are halted, so no Bitbucket run backs the CI-equivalent result yet.
3. **Snapshot values are not live-verified.** Values are covered by unit tests. The only live server available (`examples/App`) has no user-editable settings.
4. **API review items, pre-1.0** (set to suggestion in `.editorconfig`, not fixed because they change the public API):
   - RS0026/RS0027 on `SelfHost.RunAsync` (4 overloads), `AddLightFrameObservability` (2) and `MapLightFrameHealth`.
   - `ServiceFactory.RunApplication<TApplication>` has a `new()` constraint that no `BaseApplication` subclass can meet, because they all have DI constructors. The harness uses `Run<GenericService<T>>()` instead.
5. **The config folder is relative to the working directory** (`ConfigFolderBasePath` is empty by default), so running from another folder writes `Config/` there. The fix is to resolve it from `AppContext.BaseDirectory`. That is a behaviour change for existing installs, so it was left for a decision.
6. **Docs that disagree with the source**, recorded by the example work:
   - `docs/upgrade/03` says the default instance folder is `Config/default/`. The source uses `Config/` when no `--instance` is given.
   - `docs/upgrade/04` says `IModule`/`IElement` drop the command-line and config types. They still have them.
7. **Logging providers are not compiled in an example.** The NLog and Serilog wiring is described in the guide only.
8. Clean-up done 2026-12-04 (owner-approved): the stray repo-root `Config/` was removed, and the stand-in hub on port 5187 was stopped.


## Follow-up 2026-12-11 (feature branches, merge commits)

The owner asked for every step that does not need him, on feature branches merged with `--no-ff`. Each branch was audited by the parent before merging, and the merged result was built and tested.

| Merge | Branch | What |
|---|---|---|
| `3161f26` | `fix/stj-advisory` | CVE-2026-128145 / GHSA-jhxf-6qff-p2jg, published 2026-12-10, made restore fail (NU1903 under warnings-as-errors). The net8 graph of `Xpleria.LightFrame.Logging.Serilog` carried `System.Text.Json` 10.0.0. It now references 10.0.16 directly, for net8 only. The vulnerable-package scan, including transitive packages, is clean. |
| `225d8dd` | `feature/service-config-root` | Empty or relative `ConfigFolderBasePath` now resolves against the host `contentRoot`, else the cwd. On Windows, when the cwd is the system directory (any Windows service), it resolves against the executable folder, which is the Generic Host rule. `RunApplication<T>` and `RunApplicationAsync<T>` lose their `new()` constraint. |
| `550fd14` | `feature/examples-logging-settings` | The GenericHost example uses Serilog (run verified), and the guide's Serilog section is corrected to the real API. The SelfHost example module gains the user-editable `ExampleUserSettings`. |
| `24467e4` | `feature/review-hardening` | OTLP per-signal endpoint theory (all cases already correct). `SettingsSnapshot` skips and logs a failing entry, and strips `schema` case-insensitively. |
| `fc5caa3` | `fix/module-host-settings` | **Defect found by the live check:** a module that builds its own web host (SelfHost, Cloud) did not see the application's component configs, so the snapshot and the broadcaster missed them ("Following 0 settings type(s)"). Both now read configs and monitors from the application root. Legacy-store changes from a SelfHost module were sent as the raw `ConfigStore`; they now use the snapshot shape. |

Verified on `fc5caa3`:

- Release build: 0 errors, 8 S1133 warnings. Tests: 369/369.
- **Live snapshot values:** `examples/App` against the TypeScript integration suite with `XPLERIA_EXPECT_EXAMPLE_SETTINGS=1`: 7/7 passed. The payload carries `Xpleria.Example.Module.SelfHost.Settings.ExampleUserSettings` = `{ greeting: "Hello from the example", refreshSeconds: 30 }`. The server logged "Following 1 settings type(s)". This closes the open "snapshot values are not live-verified" item.

Open:

- **Possible files in `C:\Windows\System32\config` (UNVERIFIED).** Before `225d8dd`, the 2026-12-04 Windows-service smoke ran with cwd System32. Windows paths are case-insensitive, so its relative `Config` folder resolves to `System32\config`, the registry hive folder, and `dev-config.json`/`user-settings.json` were probably written there. Listing that folder needs elevation. The check script is `hermes scratch lf-smoke-win/run-elevated2.ps1`: it only lists, deletes nothing, and re-runs the smoke with the fixed build. Its elevated run timed out waiting for owner approval.
- No direct test covers the SelfHost legacy-update handler; the snapshot it sends is covered by `SettingsSnapshotTests`.
- The deprecated `Xpleria.LightFrame.Topshelf.ServiceFactory` keeps the `new()` constraint (out of scope; deprecated).
