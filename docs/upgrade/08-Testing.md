# Level 8 — Testing

## 8.1 Current state (verified)

There is **one** test project: `test/Xpleria.LightFrame.Tests` (a single suite, `ConstantsTests.cs`,
xUnit). `build/common.test.props` (imported via `test/Directory.build.props`):

- `TargetFrameworks=net10.0` (tests build net10 only — good).
- xunit **2.9.3**, xunit.runner.visualstudio **3.1.4**, Microsoft.NET.Test.Sdk **17.14.1**,
  coverlet.collector / coverlet.msbuild **6.0.4**, ReportGenerator **4.8.13** (**duplicated line** —
  copy-paste debt to clean).
- Test projects are identified by `$(MSBuildProjectName.EndsWith('.UnitTest'))`.

**Coverage:** there is effectively no meaningful test coverage of the config, DI/assembly-loading,
service-hosting, or web layers — exactly the areas being modernized (Levels 2, 3, 5, 6). The
previous guide claimed Testcontainers / Moq / `WebApplicationFactory` integration; **none** of
those exist today.

---

## 8.2 Target state (modernized)

### A. Framework + runner

Adopt **xunit.v3 (4.0.1)** with the modern runner: `xunit.v3` + `xunit.runner.visualstudio`
(no separate SDK package), `Microsoft.NET.Test.Sdk 17.14.1`, `coverlet 6.0.4`. Keep `net10.0`
for tests.

### B. Test project layout (one per public package)

```
test/
  Xpleria.LightFrame.Tests/          # core: lifecycle, config, DI, hosting (unit)
  Xpleria.LightFrame.Config.Tests/   # Level 3: IConfigRoot, lifecycle manager, IOptions binding
  Xpleria.LightFrame.Web.Tests/      # Level 6: hub wiring, routes, SPA fallback
  Xpleria.LightFrame.IntegrationTests/  # Testcontainers + WebApplicationFactory (real hosts)
```

### C. Unit tests (fast, no I/O)

- **Config (Level 3):** `IConfigRoot` path normalization; lifecycle manager missing-file →
  defaults, corrupt-file → `.bad.{ext}` + regenerate; JSON vs YAML round-trip; `IOptions` static
  vs `IOptionsMonitor` reload (touch file → assert update); **config data migration** (3.3.0 —
  legacy store → per-component files, unmatched keys logged, idempotent); **write path** (3.2.7 —
  partial update (merge/replace) → atomic write → monitor fires); **same-relative-path merge**
  (3.2.8 — dedupe by path, section conflict fails fast); **module-owned config** resolves (3.2.9);
  shared-file repair is per section (a corrupt section does not wipe siblings) and an **absent**
  section gets defaults without quarantine; the **write lock** serializes concurrent updates.
- **DI (Level 2):** discovery finds module/component/plugin types after one real load; a bad assembly
  and a bad *type* (`ReflectionTypeLoadException`) are both isolated; registration lifetimes are
  correct; plugin load/unload (collectible ALC).
- **Scanner regression tests (Phase 0, first commit — these protect the two bugs already fixed in
  `DependencyInjection/DefaultConfiguration.cs`).** Both fixes are currently untested: the only test
  file is `ConstantsTests.cs`, so a revert would be silent.
  - *Harness:* `Constants.ResetForTests()` then `Constants.Initialize(new ConstantsConfig { … })` with
    `ModulesFolderPath`/`PluginsFolderPath`/`DependenciesFolderName` pointing at a temp tree — no
    de-static refactor needed, the paths come from the POCO. Build the tree with `Modules/{m}/` holding
    a real module assembly, plus `Modules/{m}/Dependencies/` holding a throwaway assembly whose types
    must never be registered.
  - *Bug 1 — `Dependencies` was scanned.* Assert that no type from the `Dependencies` folder is
    registered. (The old code compared the **full path** from `Directory.GetDirectories` against the
    bare name `Dependencies`, so it never matched.) Assert the comparison is leaf-name and
    case-insensitive (`dependencies`, `DEPENDENCIES` also skipped).
  - *Bug 2 — a missing `Modules/Plugins` skipped the per-module scan.* **Omit `Modules/Plugins`
    entirely** and assert the per-module scan still ran (the module's component/plugin types are
    registered). On the old code the early `return` made this fail.
  - *Anti-tautology:* both tests must be demonstrated to **fail against the pre-fix implementation**;
    a test that passes either way is not a regression test. Also assert the happy path (a module in
    `Modules/{m}` is registered) so the test cannot pass by registering nothing.
- **Lifecycle (Level 1):** `InitAsync` hook ordering (`OnBeforeInit → ConfigureModule →
  LoadAll → OnStartHost → ... → OnInit → InitComponents → InitPlugins → Complete`), idempotent
  re-init (`OnAlreadyInitialized`), module/component/plugin failure tracking.
- **Hosting (Level 5):** the per-instance file lock rejects a second instance (and allows a different
  `-i/--instance`), and only a **sharing violation** is reported as contention (a permission/path
  error is not); `IHostedService.StartAsync` gates readiness with the deadlock test written against
  the chosen **ownership model** (5.2.1); graceful shutdown dispatches `ShutdownAsync`.

- **Web (Level 6):** hubs reachable; SPA fallback + assets served; **declaration timing** (a
  `ConfigureSettings` value set at load shows up in the mapped pipeline); deterministic load order
  and web-path conflict resolution; **disable semantics** (a disabled plugin's route 404s while a
  sibling's serves, and `EnableAsync` restores it); **container ownership** (a controller/hub resolves
  its dependencies under the active model); **load-moment guards** (a declaration source read too early
  throws; a base-declared member read before init throws; `GetLoadedPlugins()` still works in the
  loaded state); **the guard's documented limit** (a *consumer subclass* member read in
  `ConfigureSettings` still returns its default — asserted, so the limitation is a recorded fact);
  **load idempotence and failure** (concurrent `LoadAsync`/`InitAsync` callers await one task and load
  once; a failed load surfaces the same exception on every call and is never retried).

### D. Integration tests

- **`WebApplicationFactory<Program>`** (`Microsoft.AspNetCore.Mvc.Testing 10.0.12`) for the web
  stack: hubs reachable, SPA fallback returns `index.html`, CORS policy applied, `/health`
  (Level 7) reports healthy.
- **Testcontainers 4.15.0** for anything needing a real dependency (message broker, DB, cache):
  the generic host runs against a containerized backend in CI.

### E. Config file fixtures

Keep serializable config fixtures under `test/` (not raw inline strings) so `user-settings.json`
/ `dev-config.json` round-trip tests and the `.bad` quarantine test share one source of truth.

---

## 8.3 Migration steps

1. Migrate test project(s) to xunit.v3 + coverlet on net10.0; remove the duplicated
   `ReportGeneratorPkgVer` line.
2. Add `Config.Tests`, `Web.Tests`, `IntegrationTests` projects (opt-in per package).
3. Wire coverage into the build: `coverlet.msbuild` + `ReportGenerator` (fix the dup), enforce a
   threshold on the core packages (e.g. `Xpleria.LightFrame` + `.Config` ≥ 75% line) — gate Release.
4. Add `WebApplicationFactory` + Testcontainers integration project; ensure it runs in CI.
5. Keep the `.UnitTest` name convention (it also gates `IsTestProject` in the props).

---

## 8.4 Verification checklist

- [ ] `dotnet test` green on net10.0 with xunit.v3 + coverlet.
- [ ] Config lifecycle tests cover create/quarantine/regenerate + reload for JSON and YAML.
- [ ] Config **data-migration** + **write path** (partial update → atomic write → monitor) covered.
- [ ] Per-module `ServiceProvider` isolation is asserted (registrations do not leak across modules).
- [ ] DI discovery isolates a failing assembly; plugin `Unload()` test passes.
- [ ] `WebApplicationFactory` verifies hubs + SPA fallback; `/health` returns Healthy (Level 7).
- [ ] Testcontainers integration runs against a real container in CI.
- [ ] Coverage threshold enforced; ReportGenerator dup removed.