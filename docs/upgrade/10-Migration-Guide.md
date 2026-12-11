# Level 10 — Migration Guide

> **Warning-policy status note (2026-10-27):** The seven visible `WarningsNotAsErrors` IDs and 37 `NoWarn` IDs referenced in the Phase 0 implementation note and migration checklist are the original analyzer-policy baseline, not current policy. On `feature/modernization` after warning-cleanup group 78, no custom project-level analyzer `NoWarn` IDs remain and only S1133 is listed in `WarningsNotAsErrors`. This guide retains the original migration plan/checklists; for current results see the [warning-policy recheck](../../agent-docs/modernization-audit/recheck-2026-10-27.md).

Ordered, phase-by-phase migration from the current codebase to the state described in Levels 0–9.
This guide is **self-consistent** (the previous version contradicted itself — e.g. "remove
net10.0" then "fix net9.0→9.x", and both kept and abolished `Constants`). Here every phase has one
decision.

> **Big-picture sequencing principle:** change the **build + hosting foundation** first (phases
> 0–1), because everything else (DI, config, logging, web) slots onto the generic host and CPM.
> Config and web are additive (phases 3, 5) so existing consumers keep working during the move.
>
> **But one config decision must precede Phase 1.** The generic host *owns* `IConfiguration`, so the
> config **root source** and the **write path** (Level 3.2.4/3.2.7) have to be designed before the
> hosting rewrite — otherwise Phase 1 is reworked to accommodate them. That design work is Phase 0.5
> below (no code shipped, a decision recorded).
>
> **Breaking changes are allowed at 0.1.x.** The plan previously promised that "existing consumers
> keep compiling" while also removing `OptionSet` from `IModule` (Phase 2) — which breaks every
> module that uses `CommandLineOptions`. At 0.1.x you are permitted to break; prefer a clean cut over
> a large shim/compat-package layer that costs more than it protects. Decide per item whether to shim
> or break, and record it; do not carry an unstated blanket compat promise.

---

## Examples policy

**Owner decision — this supersedes the earlier idea of *writing new examples* as part of the upgrade,
and it supersedes the round-11 note that put `examples/` under the shared build umbrella.**

- **Goal is compilation only.** Every phase's exit gate includes:
  `dotnet build Xpleria.LightFrame.slnx` succeeds **including all `examples/*` projects**. A broken
  example fails the build.
- **Smallest change that compiles.** No behavior verification, no running the examples, no new
  features, no adoption of new idioms, no analyzer or style cleanup, no new example projects.
- **Record each edit.** Each phase's changelog lists which example files were touched and why — one
  line each.
- **Shimmed items** (kept compiling, `[Obsolete]`) require no example edit. **Broken-deliberately
  items** (see the compatibility list below) require the minimal edit — and that edit must also appear
  as a **before/after snippet** in the migration notes, because the examples are the only real
  consumers of these APIs.
- **Examples stay *outside* the shared build umbrella.** They keep their own `net8.0` TFM and get no
  analyzers and no warnings-as-errors. Bump an example's TFM only if needed to build. (Rationale: the
  old examples use APIs the plan changes, and applying warnings-as-errors and multi-TFM to them is
  scope creep — the policy is "examples build, nothing more".)
- **Expected impact — predictive, to be confirmed while executing, not fact:**
  - *Phase 1 (hosting):* `examples/App` — `Program.cs` calls `ServiceFactory.RunConsoleApplication()`
    and the project references `Xpleria.LightFrame.Topshelf`. *(Existence verified in the repo;
    whether it needs an edit is not.)*
  - *Phase 3 (config):* `ExampleSelfHostModule` overrides `IElementConfig ElementConfig` with
    `new ComponentConfig<ExampleDevConfig, EmptyJsonConfig>()`, and `ExampleDevConfig : JsonConfig`.
    *(Verified in the repo.)*
  - *Phases 5/6 (web):* `ExampleSelfHostModule` and `ExampleCloudModule` both override
    `ConfigureSettings(IWebSettings)`. *(Verified in the repo.)* The plan keeps that hook, so likely
    no edit.

---

## Phase 0 — Foundation & build (Level 0)

**Goal:** reproducible build, current TFMs, no version-pin bug, modern analyzers, **and a regression
test for the two scanner bugs already fixed**. Minimal behavior change.

0. **First commit — the scanner regression test, and the ordering it forces.** Both
   `DefaultConfiguration` fixes are currently unprotected: the only test file is `ConstantsTests.cs`
   (3 tests, all about `Constants` initialization). But the preferred 8.C approach needs an
   **injectable assembly source** (`Func<string, Assembly>` / `IAssemblySource`), which is a change to
   the code under test — and the pre-fix code has no seam. So "write the test and watch it fail" cannot
   literally come first. The required order is:
   1. **Behavior-preserving commit:** introduce the seam. No logic change.
   2. **Tests:** written and shown **failing** against the buggy logic. The two fixes already exist in
      the repo, so this means temporarily reverting them (e.g. `git stash`) to demonstrate the failure.
   3. **Fix pass:** re-apply the fixes; the tests now pass.

   Use a temp layout of `Modules/{m}/Dependencies` with **no** `Modules/Plugins` folder, and assert
   (a) `Modules/{m}/Dependencies` is **not** scanned and (b) the per-module scan still runs — i.e. the
   missing `Modules/Plugins` does not short-circuit the loop. There is **no `Constants` de-static
   prerequisite** (the paths come from the POCO) — **the seam is the prerequisite**. (Level 8.C has the
   full spec, including two traps: the scan still enumerates the **real** file system, so the temp tree
   needs **empty placeholder `*.dll` files** (the fake source never opens them); and **do not** copy one
   fixture DLL into several folders — `Assembly.LoadFrom` **returns the already-loaded assembly for the
   same identity** (verified on net10.0 during this review: the second `LoadFrom` returned the same
   instance and reported the *first* path in `.Location`; the probe is not checked into the repo), so a
   buggy scan still sees
   the type. Put these tests and `ConstantsTests` in **one xUnit `[Collection]`**, since both mutate the
   static `Constants` and xUnit parallelizes by class.)
1. Add `Directory.Packages.props`, `Directory.Build.props`, `Directory.Build.targets`,
   `global.json` (SDK `10.0.400`) at the repo root; port existing properties/versions.
   - **`examples/` stays outside the shared build-props chain, but CPM remains enabled.** The
     checked-in `examples/Directory.Build.props` is the nearest file and does not import the root
     `Directory.Build.props`; it keeps examples on their own `net8.0` TFM, outside the root analyzers
     and warnings-as-errors settings, and non-packable (`IsPackable=false`). Do not set
     `ManagePackageVersionsCentrally=false`: the root `Directory.Packages.props` is still discovered
     and enables CPM. There is no `examples/Directory.Packages.props`, and the six current example
     projects contain no `PackageReference`; if one is added later, add its version to the root
     `Directory.Packages.props`.
2. **Set `TargetFrameworks` = `net8.0;net10.0`** for libraries, `net10.0` for tests.
   **Decision:** drop net6/net7/net9 (all EOL or will be by Nov 2026). net8 stays for compat until
   it leaves support; net10 (active LTS) is primary. **Current reality to change:** `common.prod.props`
   sets `net6.0;net7.0;net8.0;net9.0;net10.0` for every `src` library (five TFMs, two of them long EOL),
   and `common.props` maps net9/net10 to `MicrosoftFrameworkPkgVer=8.0.0` — that mapping is the
   version-pin bug in item 3. `examples/*` set their own `net8.0` in the csproj — **intentionally
   outside the props chain (see the Examples policy)**.
3. **Fix the version-pin bug:** stop mapping net9/net10 → `MicrosoftFrameworkPkgVer=8.0.0`. Pin
   `Microsoft.Extensions.*` per TFM (net8 → 8.0.x, net10 → 10.0.12) via CPM conditions.
4. Replace `StyleCop.Analyzers 1.2.0-beta.556` with Meziantou 3.0.290 + Roslynator 5.0.0 +
   Sonar 10.35.0 (keep NetAnalyzers 10.0.400). Remove the `SA1210` `NoWarn`.
   **Phase 0 implementation note:** ~556 baseline findings led to seven correctness/security-
   adjacent IDs in `WarningsNotAsErrors` (`MA0009`, `MA0134`, `S1699`, `S2139`, `S3881`,
   `S4036`, `S6444`): they print in Release but do not fail it. The other 37 style IDs stay
   in `NoWarn` and do not print. Exit: Phase 2 for MA0134/S1699/S3881 (hosting/DI/lifetimes),
   Phase 3 for MA0009/S6444 (configuration/input), Phase 4 for S2139 (logging), and
   Phase 5 for S4036 (web/process launching) and the suppressed style rules. Remove exemptions when findings are resolved.
5. Move Release pack/symbol targets out of `common.prod.props` into
   `Directory.Build.props`/`.targets`; delete the `build/` folder and the `src`/`test`
   `Directory.build.*` shims — **but only after the root `Directory.Build.props` covers what they
   did.** The test project's test packages (xunit, `Microsoft.NET.Test.Sdk`, coverlet) reach it solely
   through `test/Directory.build.props` importing `build/common.test.props`; removing the shim without
   a replacement leaves the test project with no test framework. Two defects to fix while you are in
   there, neither of which the plan previously mentioned:
   - The file is **`test/Directory.build.props`** (lowercase `b`). MSBuild's implicit search looks for
     `Directory.Build.props`; this only resolves because Windows is case-insensitive. **CI is Linux**
     (`bitbucket-pipelines.yml` → `mcr.microsoft.com/dotnet/core/sdk:3.1`), so the import is not
     guaranteed there. Rename to `Directory.Build.props` (and note that CI file is itself stale: a 3.1
     SDK cannot build `net8.0;net10.0`, and it invokes `jb inspectcode` on a `.sln` while the repo has
     `.slnx`).
   - `common.test.props` sets `IsTestProject` only when the project name ends `.UnitTest`, but this
     project is `Xpleria.LightFrame.Tests`. **Resolved during this review — this is dead code, not a
     defect:** `Microsoft.NET.Test.Sdk` sets `<IsTestProject>true</IsTestProject>` unconditionally in its
     own props, and the project already reports `IsTestProject=true` today. The rename would be
     **cosmetic**; skip it, or drop the redundant condition from the props.
6. **Replace the CI pipeline so the whole solution — examples included — is built and tested.**
   `bitbucket-pipelines.yml` currently cannot run at all: `mcr.microsoft.com/dotnet/core/sdk:3.1` is
   too old for `.slnx` **and** for `net8.0;net10.0`, and the lint step invokes
   `jb inspectcode ${SOLUTION_NAME}.sln` while the repo has `Xpleria.LightFrame.slnx`. Requirements:
   - Build and test the **solution**, not a hand-picked project list. `Xpleria.LightFrame.slnx` already
     contains all six `examples/*` projects, so a solution build is what stops examples rotting — **a
     broken example must fail the build**.
   - **Examples are exempt from the umbrella — deliberately.** They stay outside it (own `net8.0` TFM,
     no analyzers, no warnings-as-errors) per the **Examples policy**; item 1 adds the
     `examples/Directory.Build.props` that keeps the root props from leaking in. The requirement here is
     only that the **solution build covers them**, so a broken example fails the build.
   - **Stop packing on every build.** `common.prod.props` sets `GeneratePackageOnBuild=true` for Release
     library builds, so a plain `dotnet build -c Release` produces `.nupkg`s and copies them to
     `outputs/packages` (via `$(SolutionDir)`). Move packaging to an explicit `dotnet pack` step; a build
     gate should not have publishing side effects.
   - `dotnet test` must run the scanner tests (item 0) and fail the build on failure.
   - **Drop the empty `/examples/Console/` solution folder** — no new example is being added (Examples
     policy).
7. **Gate:** `dotnet build /t:Rebuild` succeeds on net8+net10 **including all `examples/*` projects**;
   Release **warnings-as-errors for `src/` and `test/` only**, except the seven visible
   `WarningsNotAsErrors` rules (examples are exempt — Examples policy); **and `dotnet test` green
   including the new scanner test** (baseline today: 3 tests pass).

> Phase 0 is otherwise kept as written, plus the items above. The per-TFM CPM conditions (Level 0.3)
> stay as the required build fix — the earlier draft's snippet carried an unconditional `net10.0` group
> while the text said to condition per TFM. New since round 9: the scanner regression test and its
> seam-first ordering (item 0), the test-props shim hazards (item 5), the CI pipeline replacement that
> builds examples (item 6), the `dotnet test` gate (item 7), and — **round 12** — the **Examples
> policy** (examples compile, nothing more, outside the umbrella), which reverses round 11's "examples
> under the root props umbrella" and adds the `examples/Directory.Build.props` exemption to item 1.

---

## Phase 0.5 — Config root + write path design (Level 3, decision only)

**Goal:** decide the config shape *before* hosting owns `IConfiguration`, so Phase 1 does not have to
be revisited. No code ships in this phase.

1. **Root source:** where does the config root come from — CLI `--config-root` (System.CommandLine
   `SetAction`), env var, `appsettings`, or the current `constants` file? Record the precedence.
2. **Before the container:** confirm the root and the `IComponentConfig` list are obtainable from
   `builder.Configuration` + `IServiceCollection` descriptors — **without** `BuildServiceProvider()`.
3. **Module-owned config bridge:** decide the Level 3.2.9 answer — host-tier declaration (a) or
   module-tier configuration (b) — so module/plugin settings actually reach `IConfiguration`. This is
   the prerequisite that per-module DI isolation makes non-obvious.
4. **Three-moment lifecycle + web-server ownership:** name the moments (Level 1.2.1) — **compose**
   (scan, config, and the service-side web registrations, before `Build()`), **load** (modules/plugins
   resolved, `ConfigureSettings`/`ConfigurePlugin` run, conflicts resolved — after `Build()`),
   **pipeline** (`ConfigureAppInternal` on the built `WebApplication`), **start** (`StartAsync`) — and
   decide the ownership model — host (`GenericWebHostService`) or module (today's `SelfHostModule`) —
   per Level 5.2.1. This determines which readiness semantics the deadlock test asserts.
5. **Write path:** decide partial-update semantics (`JsonNode` merge vs full replace, incl. array/null
   rules — Level 3.2.7) and the schema source (hand-authored vs `JsonSchemaExporter`-generated).
6. **Merge + repair rule:** decide the shared-relative-path merge (Level 3.2.8 — `(RelativePath,
   Format)`) and confirm repair is **per section** with **absent ≠ corrupt** (Level 3.2.3).
7. **UI-edit whitelist:** decide the `UserEditable` opt-in so the hub cannot write dev-config
   sections (Level 3.2.7).
8. **Data migration:** decide the legacy-store → per-component migration (Level 3.3.0) and the
   `configVersion` scheme.
9. **Gate:** decisions recorded in Level 3; no code. Phase 1 can then build the host with a known
   config contract.

> **Deferred to the Phase 5 gate (not blocking Phase 1).** The *web-specific* decisions — the
> declaration mechanism split, plugin web-path conflict policy, disable semantics, and web-layer
> container ownership — are deliberately **not** in this list. Model (2) is retained through Phase 1
> (5.2.1), so none of them constrains Phase 1. They are decided in **Phase 5.0** below.

---

## Phase 1 — Host on the generic host (Level 5)

**Goal:** services/hosting run on `Microsoft.Extensions.Hosting`; single-instance is a per-instance
file lock; signals are handled by the host. Highest-leverage step — DI, logging, config, and web all
mount on it.

1. Add `Microsoft.Extensions.Hosting` (+ `.WindowsServices`/`.Systemd`) 10.0.12.
2. Rewrite `ServiceFactory.RunAsync<TService>` to `Host.CreateApplicationBuilder`; keep the public
   signature as a shim. Add an `IHostedService` adapter (`ApplicationHostedService`, Level 5) whose
   `StartAsync`/`StopAsync` call `IApplication.InitAsync`/`ShutdownAsync` — **`IHostedService`, not
   `BackgroundService`**, so readiness is deterministic.
3. Replace `ServiceStartupCoordinator.EnsureSingleInstance` process-name counting with a
   **per-instance file lock** in a writable machine-scoped directory (Level 5.2) — no `Mutex` across
   `await`, no named `Semaphore` (Windows-only).
4. Fold `ServiceSignalRegistrar`/`ServiceLifecycleRunner` into the host (Ctrl+C/SIGTERM/service stop).
5. Make `GenericService<...>`/`ApplicationService` thin adapters over `IHostedService` (resolve
   `TApplication` from DI, not `new()`).
6. **Gate:** console + Windows service + systemd run off one host path; graceful shutdown works; a
   module whose init needs the server is covered by a deadlock test.

---

## Phase 2 — Abstractions & DI (Levels 1, 2)

**Goal:** contracts free of legacy dependencies; discovery that fails per-assembly, not globally.

1. Remove `Mono.Options` from `IModule`/`IOptionsProvider` (Level 1); modules read args via
   `IConfiguration`. **This is a deliberate break** — modules using `CommandLineOptions` must change;
   at 0.1.x that is allowed (see the sequencing note above).
2. **Decision (recorded):** keep the generic `IModule<TComponent>`/`IModule<TComponent,TPlugin>`
   hierarchy and the `IFirstClassElement`/`IPlugin` split (Level 1.2). Do not collapse onto one
   `IModule` and do not add `ConfigureModuleAsync`.
3. Fix the two `DefaultConfiguration.AddModulesAndPlugins` scanner bugs first (Level 2.1.1).
4. Load each assembly once and tolerate `ReflectionTypeLoadException` per type
   (`e.Types.Where(t => t != null)`) — **do not add `MetadataLoadContext`** (2.2.A); keep the real
   `IsAssignableFrom` check; register via **Scrutor 7.0.0**; log skipped assemblies. Do not claim
   reflection-based discovery is AOT-safe.
5. Remove the `AppDomain.CurrentDomain.AssemblyResolve` hooks (core/Topshelf/Cloud); replace with
   scoped `ModuleLoadContext` resolving or delegate discovery (Level 2) — unifying only the `_shared`
   contract assemblies and trying the default context **before** the plugin folder for the rest.
6. **Preserve the per-module `ServiceProvider`** (Level 2.2.B): Scrutor populates it; keyed services
   in a single root container are not isolation.
7. Delete the DEBUG `~/.nuget/packages` probing path in `AssemblyResolver`.
8. **Gate:** discovery finds modules/components/plugins, isolates one bad assembly, and keeps each
   module's provider separate; net8+net10 build clean. (Runtime-reload ALC only if that requirement
   materializes — see Level 2.)

---

## Phase 3 — Configuration system (Level 3)

**Goal:** the Modular Configuration System from `.NET-Config-System.md`, additive.

1. Add **`Xpleria.LightFrame.Configuration`** (net8;net10) with `IConfigRoot`, `IComponentConfig`,
   `ConfigFileFormat`, `ConfigLifecycleManager` (real `System.Text.Json` bodies — not stubs),
   `IOptions` binding; YAML and any `AddYamlFile` provider are deferred.
2. Add `IApplicationContext.Root` (`IConfiguration`) built by `BaseApplication` from the config
   root; keep old `DevConfigStore`/`UserSettingsStore` for compat.
3. Mark static `Constants` `[Obsolete]`; new code reads layout from the config package.
4. Move `-c/--constants`, `-i/--instance` from `Mono.Options` to `System.CommandLine 2.0.12` /
   `IConfiguration` command-line provider.
5. Keep `Xpleria.LightFrame.NewtonsoftJson` as the compat package for the legacy store; migrate
   serialization to `System.Text.Json`.
6. Implement the **write path** (Level 3.2.7): `SettingsHub.UpdateSettings` partial update with the
   documented merge/array/null rules, atomic write, monitor re-broadcast; schemas served from
   `IComponentConfig`; only `UserEditable` components writable.
7. Resolve the **module-owned config bridge** (Level 3.2.9) so module/plugin settings reach
   `IConfiguration`, and make file repair **per section** (Level 3.2.3) so one bad section cannot
   wipe its neighbours.
8. Implement the **same-relative-path merge rule** (Level 3.2.8).
9. Run the **config data migration** (Level 3.3.0): legacy `dev-config.json`/`user-settings.json`
   → per-component files, idempotent, unmatched keys logged, `configVersion` recorded.
10. **Gate:** create/quarantine/regenerate + `IOptions`/`IOptionsMonitor` reload verified (Level 8);
    module-owned config resolves; legacy data migrates; old store consumers still build.

---

## Phase 4 — Logging & observability (Levels 4, 7)

**Goal:** structured logging on the host; opt-in metrics/tracing/health.

1. Move provider wiring from static `LightFrameLogging.Configure` to `builder.Logging`; drive
   filter levels from the `Logging` config section (drop `AddFilter("*", Trace)`).
2. Apply the rule-specific NetAnalyzers checks configured in `.editorconfig`: CA2254 (template
   must be constant), CA2017 (template/argument count), CA1727 (PascalCase for named placeholders),
   and CA1848 (`LoggerMessage` delegates). Do not attribute ordinal-placeholder findings to CA1727;
   it does not flag ordinal placeholders. (`Microsoft.Extensions.Logging.Analyzers` does not exist —
   do not add it.)
3. Add **`Xpleria.LightFrame.Observability`** (OpenTelemetry 1.19.1 + health checks 10.0.12):
   `ActivitySource`/`Meter`, `/health` via `LightFrameHealthCheck` (backed by
   `IApplicationContext`), OTLP export.
4. Add `Xpleria.LightFrame.Logging.Serilog` (`Serilog.Extensions.Hosting 10.0.0`) alongside the
   existing `AddLightFrameNLog`.
5. **Gate:** structured logs carry `TraceId`/`SpanId`; `/health` reflects real framework state;
   core packages have zero observability deps.

---

## Phase 5 — Web stack (Level 6)

### Phase 5.0 — Web design gate (decide before touching the pipeline)

These were pulled out of Phase 0.5 because they do **not** block Phase 1 (model 2 is retained through
it) and only become load-bearing here. Decide and record them, still without code:

0. **First task of this gate — settle the `MapStaticAssets` question empirically.** Before deciding
   anything else about static assets, spend the ten minutes: build a throwaway app that registers an
   `EmbeddedFileProvider` mount **and** calls `MapStaticAssets()`, then request an embedded asset. The
   plan's 6.2.C correction rests on the framework docs (build-time discovery via the static-web-assets
   manifest), which is good evidence but not a test. The outcome decides step 4 of the Phase 5 list
   below: if `MapStaticAssets` cannot serve embedded resources, `UseStaticFiles` + `EmbeddedFileProvider`
   stays exactly as it is and the change shrinks to nothing.

1. **Declaration mechanism (Level 6.2.0):** confirm the split — service-side pieces registered
   pre-`Build()` with deferred options; the **load** moment (`LoadAsync` → `ConfigureSettings`/
   `ConfigurePlugin`/conflict resolution) running right after `Build()`, before `ConfigureAppInternal`.
   Confirm **no constructor change and no interim provider**, confirm the **element lifecycle contract**
   (1.2.2 — `ILoadableElement.LoadAsync` with `InitAsync` self-loading, so model (2) is unchanged), and
   confirm the **load-moment guards** (6.2.0) that turn the `ConfigureSettings` timing change into a
   loud failure instead of a changelog note.
2. **Plugin web-path conflict policy:** fail-fast (recommended default) vs first-wins, on a
   **deterministic** load order; how excluded plugins surface in health/status.
3. **Disable semantics:** confirm "mappings static, availability dynamic"; the owner-metadata + single
   gating middleware approach; and whether open SignalR connections are aborted or left until
   reconnect.
4. **Web-layer container ownership (Level 2.2.D):** which container serves controllers/hubs, and that
   forwarded services use **delegating factories**, not re-registration.

**Goal:** minimal APIs + `System.Text.Json` SignalR + embedded static assets served correctly.

1. Re-type `WebModule`/`SelfHostModule`/`CloudModule` composition from `IApplicationBuilder` to
   `WebApplication` (keep the single `ConfigureAppInternal` point as the *pipeline* moment), and
   settle on **host-owned** `GenericWebHostService` (Level 5.2.1, model 1) — mappings are **declared
   in the load moment** (after `Build()`) and applied in the pipeline moment (1.2.1), not produced by
   module `InitAsync`.
2. Implement the declaration mechanism (Level 6.2.0): service-side pieces registered pre-`Build()`
   with deferred options; `ConfigureModule()`/`ConfigureSettings`/`ConfigurePlugin` moved to the
   **load** step (right after `Build()`, before `ConfigureAppInternal`); load order made
   deterministic; plugin web-path conflicts resolved before mapping; owner metadata + one gating
   middleware after `UseRouting` so `DisableAsync` returns 404 without remapping. Settle which
   container serves controllers/hubs (Level 2.2.D) in the same phase, using **delegating factories**
   for forwarded services.
3. Drop `AddNewtonsoftJsonProtocol` + `SignalR.Protocols.NewtonsoftJson`; keep the wire contract
   via explicit `AddJsonProtocol` options (camelCase, named enums, ignore-null, UTC) and verify
   against the TypeScript client.
4. **Keep `UseStaticFiles(EmbeddedFileProvider)`** for module/plugin `WebRoot` assets — `MapStaticAssets`
   serves build-time-discovered assets only (Level 6.2.C); add it only for the host app's own build-time
   assets. Keep SPA fallback (`MapFallbackToFile`).
5. `SettingsHub`/`WebApplication` read settings through `IOptionsMonitor<TSettings>` and use the
   Phase 3 write path.
6. **Gate:** hubs reachable, SPA fallback + assets work, MVC/SignalR mappings carry over
   (`SignalRMapping<THub>`/`MvcRouteMapping` already target `IEndpointRouteBuilder`), a disabled
   plugin's route returns 404 while a sibling's serves, and the
   **TypeScript client** still interoperates (hub method names/signatures + settings payload).

---

## Phase 6 — Testing, packaging & CI (Levels 8, 9)

**Goal:** trustworthy releases.

1. Migrate tests to xunit.v3 + coverlet on net10; add `Config.Tests`, `Web.Tests`,
   `IntegrationTests` (`WebApplicationFactory` + Testcontainers 4.15.0); enforce coverage gates
   (fix the duplicated `ReportGeneratorPkgVer`).
2. Add GitVersion (or NB.GitVersioning `version.json`); delete hardcoded `Version=0.1.3`.
3. Enable `EmbedUntrackedSources`, `ContinuousIntegrationBuild`, repo metadata; keep snupkg.
4. Wire pack + publish (NuGet.org on `release/`/tag) + Dependabot into `bitbucket-pipelines.yml`
   (or mirror to GitHub Actions).
5. **Gate:** `dotnet test` green, coverage threshold enforced, deterministic reproducible packages
   signed with symbols; net8+net10 artifacts published.

---

## Rollout summary table

| # | Phase | Level | Risk | Additive? |
|---|-------|-------|------|-----------|
| 0 | Foundation/build | 0 | Low | No (refactor) |
| 0.5 | Config root + write-path design | 3 | Low | No code |
| 1 | Hosting on generic host | 5 | **High** | No |
| 2 | Abstractions + DI/assembly | 1, 2 | Medium | No |
| 3 | Modular config system | 3 | Medium | Partly (new package; data migration) |
| 4 | Logging + observability | 4, 7 | Low | Mostly yes |
| 5.0 | Web design gate | 6 | Low | No code |
| 5 | Web stack (minimal APIs) | 6 | Medium | No (TS client coordinated) |
| 6 | Testing, packaging, CI | 8, 9 | Low | Yes |

**Compatibility during migration (corrected).** The earlier blanket promise ("existing consumers
keep compiling") contradicted Phase 2, which removes `OptionSet` from `IModule` and therefore breaks
every module using `CommandLineOptions`. At **0.1.x you are allowed to break**, and it is cheaper than
carrying a shim layer. State the policy per surface instead:

- **Shimmed (kept compiling, `[Obsolete]`):** `ServiceFactory.Run*` entry points, `Constants`,
  the legacy config store, Topshelf packages — cheap to keep and used directly in `Program.cs`.
- **Broken deliberately (documented in the changelog):** `IModule.CommandLineOptions`,
  `SelfHostModule.ConfigureHost(IWebHostBuilder)` (it mutates the builder before `Build()`, when no
  module instance exists under host-owned serving — Level 5.2.1; replacement: a pre-`Build()`
  application/entry-level hook or an assembly-level registration), **the `ElementConfig` family**
  (`IElementConfig`, `ComponentConfig<TDevConfig,TUserSettings>`, `JsonConfig`, and the
  `IElement.ElementConfig` property — classification and before/after snippet in Level 1.2.3, chosen
  because `JsonConfig` is Newtonsoft-based and the next sentence forbids exactly that), and anything
  else whose shim would be larger than the migration. Do not keep `NewtonsoftJson` compat machinery
  "just in case" unless a real consumer needs it; if none do, drop it rather than shipping it.
  Each broken item needs its minimal **example** edit recorded and shown as before/after, since the
  examples are the only real consumers (see the Examples policy).
- **Added (additive, no break — *provided the defaults ship*):** `ILoadableElement.IsLoaded` /
  `LoadAsync` on `IModule` and `IApplication` **with default implementations** (Level 1.2.2), the
  application-level `LoadAsync` orchestration step, and the deferred-options hooks that replace the
  moved module hooks. If the defaults are dropped, this becomes a breaking change for anyone
  implementing the interfaces directly — so either ship the defaults or use the
  `module is ILoadableElement` check.
- **Changed in *timing*, not signature (must be called out):** `ConfigureSettings`/`ConfigureModule`
  now run in the **load** moment — after `Build()` but **before** `OnInitAsync` and before components
  and plugins are initialized (Level 6.2.0). An override that reads an initialized component's state
  from `ConfigureSettings` breaks even though it still compiles. Document it as a behavioral change;
  the container *is* available, so reading `IConfiguration`/`IOptions` is now supported.
- The `NewtonsoftJson` compat package exists **only** to absorb the legacy store for consumers who
  have not migrated config; it is not a general serialization escape hatch.

---

## Final verification checklist

- [ ] net8.0 + net10.0 build green, Release `TreatWarningsAsErrors` **for `src/`+`test/` (examples
      exempt)**, with the seven visible `WarningsNotAsErrors` exceptions resolved and removed
      and the 37 style `NoWarn` exemptions cleaned up by their exit phases; no version-pin bug
      (per-TFM CPM conditions in place).
- [ ] **Examples policy honored:** `dotnet build Xpleria.LightFrame.slnx` succeeds **including all
      `examples/*` projects**; each example was changed only as far as compilation required; each edit
      is recorded in a phase changelog with a before/after snippet for broken-deliberately items.
- [ ] **Examples stay OUTSIDE the shared build umbrella** (own `net8.0` TFM, no analyzers, no
      warnings-as-errors) with an `examples/Directory.Build.props` that does not import the root.
- [ ] **`ElementConfig` family classified** — `IElementConfig`, `ComponentConfig<,>` and `JsonConfig`
      are broken deliberately and `IElement.ElementConfig` is dropped (Level 1.2.3), recorded in the
      shim/break lists above.
- [ ] **Scanner test ordering respected:** the injectable assembly source landed as a
      behavior-preserving commit first, then the tests were shown failing against the buggy logic, then
      the fixes (Phase 0 item 0 / Level 8.C).
- [ ] Config root + write path decided **before** hosting (Phase 0.5); the four initialization moments
      (compose before `Build()`, load + pipeline after, async start in `StartAsync`) named in Levels 1/5;
      the web-specific decisions taken at the **Phase 5.0** gate.
- [ ] `dotnet test` green; config lifecycle + reload, discovery isolation, lifecycle ordering,
      hub/SPA, and health checks covered.
- [ ] No `Assembly.LoadFrom`/`AppDomain.AssemblyResolve`/`Mono.Options`/`Newtonsoft.Json`/Topshelf
      in the modern production paths (compat packages only, `[Obsolete]`).
- [ ] The two `DefaultConfiguration` scanner bugs are fixed; per-module `ServiceProvider` isolation
      preserved.
- [ ] Modular config (`IConfigRoot`/`IComponentConfig`/create/quarantine/regenerate) per spec;
      legacy config data migrated; partial-update + schema write path implemented.
- [ ] Single-instance via per-instance file lock; generic-host Windows service + systemd both work;
      the server-dependent-module deadlock case is tested.
- [ ] Module-owned config reaches `IConfiguration` (bridge decided); shared-file repair is per section.
- [ ] TypeScript client compatible with the new SignalR JSON protocol and settings write path.
- [ ] Deterministic, SourceLinked, GitVersioned packages published to NuGet.