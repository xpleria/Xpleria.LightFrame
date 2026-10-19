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
  defaults, corrupt-file → `.bad.{ext}` + regenerate; JSON round-trip; `IOptions` static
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
  - *Ordering — the seam comes first.* The preferred approach below needs an **injectable assembly
    source**, which is a change to the code under test, and the pre-fix code has no seam. So the test
    cannot be written before the seam exists. Sequence: **(1)** a behavior-preserving commit that adds
    the seam (no logic change), **(2)** the tests, shown **failing** against the buggy logic — the two
    fixes already exist in the repo, so demonstrate the failure by temporarily reverting them (e.g.
    `git stash`), **(3)** re-apply the fixes; the tests pass.
  - *Harness:* `Constants.ResetForTests()` then `Constants.Initialize(new ConstantsConfig { … })` with
    `ModulesFolderPath`/`PluginsFolderPath`/`DependenciesFolderName` pointing at a temp tree. There is
    **no `Constants` de-static prerequisite** — the paths come from the POCO — **but the seam is the
    prerequisite** (see the ordering above).
  - *Harness — real directories, fake assemblies.* The scan still enumerates the **real** file system,
    so the temp tree must contain **empty placeholder `*.dll` files** where the scan looks. The fake
    source never opens them; they exist only so `Directory.GetFiles(folder, "*.dll")` yields the
    expected paths.
  - *Fixtures — a copied assembly is **not** a distinct fixture.* `Assembly.LoadFrom` returns the
    already-loaded assembly for the same identity, so copying one fixture DLL into several folders
    gives you one `Assembly`. *(**Verified** on net10.0 during this review: the second `LoadFrom`
    returned the **same instance** and reported the *first* path in `.Location`; the probe is not
    checked into the repo, so this is not reproducible from the repo alone.)* A buggy scan therefore
    still "sees" the type and the test passes. Two workable approaches:
    - **Preferred: a loader seam.** The bugs are about *which folders are scanned*, so make the
      assembly source injectable (`Func<string, Assembly>` / an `IAssemblySource`) and assert the **set
      of paths the scan attempts**, with a fake source that returns a canned assembly. No fixtures at
      all, immune to identity caching, and it is the same seam the Level 2 rewrite needs
      (`ModuleLoadContext`/`AssemblyDependencyResolver`). It also lets the base-directory filter from
      2.1.1 #4 be tested directly, which no real-assembly test can do cheaply.
    - **If you want end-to-end registration assertions**, give each folder **its own assembly
      identity**: separate tiny fixture projects (each with a distinct `AssemblyName`), or emit them
      with `PersistedAssemblyBuilder` (net9+; the test TFM is net10.0). Never one DLL copied to
      several paths. **Fixture projects and data live under `test/`, never `examples/` — see 8.F.**
  - *Isolation — `Constants` is global mutable static.* The test mutates `Constants` via
    `ResetForTests()`/`Initialize`, and `ConstantsTests` already does the same. xUnit parallelizes by
    **collection** (class), so two classes touching `Constants` race and flake. Put the scanner tests
    and `ConstantsTests` in **one `[Collection("Constants")]`** (a `[CollectionDefinition]` with
    `DisableParallelization = true` if you want it enforced), and treat that collection as the
    documented home for every test that touches `Constants` until Phase 3 removes the need.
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

### F. Fixture placement — under `test/`, never under `examples/`

Everything whose purpose is to *assert* behavior lives under `test/`: fixture projects
(`test/Fixtures/…`), config fixtures, and the legacy-store data for 3.3.0. Fixture projects should be
`ProjectReference`d by the test project (or built as part of the solution) so CI builds them and they
cannot rot — being built by CI does **not** mean they belong in `examples/`.

`examples/` is not a fixture home, and here that is not just tidiness:

- **The legacy store is deliberately wrong** — assembly-qualified-name keys and the old layout. Sitting
  under `examples/` it reads as a bug, and someone will "fix" it, destroying the migration test's
  premise. A fixture is allowed to be intentionally stale; an example is not.
- **The scanner fixtures are deliberately broken assemblies** for the failure-isolation tests
  (2.2.A / 8.C). A build that must stay green for readers cannot host them.
- Examples are human-facing samples that CI builds as shipping-quality code (Phase 0 CI). Fixtures are
  inputs to tests. Two different contracts; do not mix them in one directory.

**The scenarios once proposed as "new examples" are fixtures, not examples.** The upgrade is **not**
adding example projects (see the Examples policy in Level 10). Each of these is a **test fixture under
`test/`**, placed per the rule above:

- two components sharing one relative path (→ 3.2.8 merge-key case);
- a `UserEditable` component vs a non-editable one (→ the settings-hub write whitelist);
- a corrupt section (→ 3.2.3 per-section quarantine);
- a plugin with a private dependency version (→ 2.2.C load-context resolution);
- a plugin web-path conflict (→ the 6.2.0 conflict policy);
- a disabled plugin whose route answers 404 (→ the gating middleware).

---

## 8.3 Migration steps

1. Migrate test project(s) to xunit.v3 + coverlet on net10.0; remove the duplicated
   `ReportGeneratorPkgVer` line.
2. Add `Config.Tests`, `Web.Tests`, `IntegrationTests` projects (opt-in per package).
3. Wire coverage into the build: `coverlet.msbuild` + `ReportGenerator` (fix the dup), enforce a
   threshold on the core packages (e.g. `Xpleria.LightFrame` + `.Config` ≥ 75% line) — gate Release.
4. Add `WebApplicationFactory` + Testcontainers integration project; ensure it runs in CI.
5. Keep the `.UnitTest` name convention — but the reason is **not** `IsTestProject`. **Verified during
   this review:** `Microsoft.NET.Test.Sdk` sets `<IsTestProject>true</IsTestProject>` unconditionally in
   its own props, and `test/Xpleria.LightFrame.Tests` already reports `IsTestProject=true` today
   (`dotnet msbuild -getProperty:IsTestProject`) despite not ending `.UnitTest`. So the props condition
   is **dead code** and renaming is **cosmetic** — do not do it as a fix (Phase 0 item 5).
6. Put fixture projects and fixture data under `test/`, never `examples/` (8.F), and make sure CI builds
   them (Phase 0 item 6) so they cannot rot.

---

## 8.4 Verification checklist

- [ ] `dotnet test` green on net10.0 with xunit.v3 + coverlet.
- [ ] Config lifecycle tests cover create/quarantine/regenerate + reload for JSON; additional formats require an approved extension and lifecycle tests.
- [ ] Config **data-migration** + **write path** (partial update → atomic write → monitor) covered.
- [ ] Per-module `ServiceProvider` isolation is asserted (registrations do not leak across modules).
- [ ] DI discovery isolates a failing assembly; plugin `Unload()` test passes.
- [ ] `WebApplicationFactory` verifies hubs + SPA fallback; `/health` returns Healthy (Level 7).
- [ ] Testcontainers integration runs against a real container in CI.
- [ ] Coverage threshold enforced; ReportGenerator dup removed.
- [ ] **Examples policy honored:** the examples compile with the smallest possible edit; no behavior
      verification, no new examples, examples remain **outside** the umbrella (Level 10).
- [ ] **Examples are built by CI.** `dotnet build Xpleria.LightFrame.slnx` fails when an example breaks.
- [ ] **`ElementConfig` family classified** — `IElementConfig`, `ComponentConfig<,>`, `JsonConfig` and
      the `IElement.ElementConfig` property each have a recorded shim/break decision (Level 1 §1.2.3 /
      Level 3.3.1 step 9).
- [ ] **Scanner test ordering respected:** seam commit first, then tests shown failing against the buggy
      logic, then the fixes (8.C); the temp tree carries empty placeholder `*.dll` files.