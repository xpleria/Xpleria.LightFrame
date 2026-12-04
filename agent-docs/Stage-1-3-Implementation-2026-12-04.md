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

## Verification (run by the implementer, 2026-12-04)

- Release and Debug whole-solution rebuilds: 0 errors. The 8 warnings are the retained S1133 deprecations.
- Test suite: 323 passed, 0 failed (net8.0 + net10.0). It was 299 before. New tests: legacy-store boundary (5), constants reader (2), settings snapshot (4), OTLP all-signals (1), each on both TFMs.
- `dotnet pack`: 13 packages. Only `Xpleria.LightFrame.NewtonsoftJson` depends on Newtonsoft.Json.
- TS client: `npm ci`, typecheck, 27 unit tests and the build all pass. Live run against the real framework (`examples/App`, SignalR on `localhost:8400`): 6/6 integration tests pass, and the raw `SettingsUpdated` was `{"list":{}}` (that app has no user-editable settings).
- `examples/GenericHost`: run with `--run-for=3`. It read its settings, logged the greeting, shut its module and component down, and exited with 0.

## Open (scope facts, not done)

1. **Real Windows-service and systemd runs are unverified.** The harness is built. The systemd-in-Docker run was blocked (no consent to pull an image or run a privileged container). Windows needs an elevated shell. Procedures: `tools/service-smoke/README.md`.
2. **Snapshot values are not live-verified.** Values are covered by unit tests. The only live server available (`examples/App`) has no user-editable settings.
3. **API review items, pre-1.0** (set to suggestion in `.editorconfig`, not fixed because they change the public API):
   - RS0026/RS0027 on `SelfHost.RunAsync` (4 overloads), `AddLightFrameObservability` (2) and `MapLightFrameHealth`.
   - `ServiceFactory.RunApplication<TApplication>` has a `new()` constraint that no `BaseApplication` subclass can meet, because they all have DI constructors. The harness uses `Run<GenericService<T>>()` instead.
4. **The config folder is relative to the working directory** (`ConfigFolderBasePath` is empty by default), so running from another folder writes `Config/` there. The fix is to resolve it from `AppContext.BaseDirectory`. That is a behaviour change for existing installs, so it was left for a decision.
5. **Docs that disagree with the source**, recorded by the example work:
   - `docs/upgrade/03` says the default instance folder is `Config/default/`. The source uses `Config/` when no `--instance` is given.
   - `docs/upgrade/04` says `IModule`/`IElement` drop the command-line and config types. They still have them.
6. **Logging providers are not compiled in an example.** The NLog and Serilog wiring is described in the guide only.
7. **Clean-up for the owner:**
   - The stray untracked repo-root `Config/` folder, from an early example run, is still there. Deleting it was not authorized.
   - The TypeScript agent's stand-in hub (`hubprobe`, port 5187, Hermes scratch) may still be running.
