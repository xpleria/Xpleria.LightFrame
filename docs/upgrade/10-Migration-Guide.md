# Level 10 — Migration Guide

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

## Phase 0 — Foundation & build (Level 0)

**Goal:** reproducible build, current TFMs, no version-pin bug, modern analyzers. No behavior change.

1. Add `Directory.Packages.props`, `Directory.Build.props`, `Directory.Build.targets`,
   `global.json` (SDK `10.0.400`) at the repo root; port existing properties/versions.
2. **Set `TargetFrameworks` = `net8.0;net10.0`** for libraries, `net10.0` for tests.
   **Decision:** drop net6/net7/net9 (all EOL or will be by Nov 2026). net8 stays for compat until
   it leaves support; net10 (active LTS) is primary.
3. **Fix the version-pin bug:** stop mapping net9/net10 → `MicrosoftFrameworkPkgVer=8.0.0`. Pin
   `Microsoft.Extensions.*` per TFM (net8 → 8.0.x, net10 → 10.0.12) via CPM conditions.
4. Replace `StyleCop.Analyzers 1.2.0-beta.556` with Meziantou 3.0.290 + Roslynator 5.0.0 +
   Sonar 10.35.0 (keep NetAnalyzers 10.0.400). Remove the `SA1210` `NoWarn`.
5. Move Release pack/symbol targets out of `common.prod.props` into
   `Directory.Build.props`/`.targets`; delete the `build/` folder and the `src`/`test`
   `Directory.build.*` shims.
6. **Gate:** `dotnet build /t:Rebuild` clean on net8+net10, Release warnings-as-errors.

> Phase 0 is otherwise kept as written. The only required fix is the **per-TFM CPM conditions**
> (Level 0.3) — the earlier draft's snippet carried an unconditional `net10.0` group while the text
> said to condition per TFM.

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
4. **Write path:** decide partial-update semantics (`JsonNode` merge vs full replace, incl. array/null
   rules — Level 3.2.7) and the schema source (hand-authored vs `JsonSchemaExporter`-generated).
5. **Merge + repair rule:** decide the shared-relative-path merge (Level 3.2.8) and confirm repair is
   **per section**, not per file (Level 3.2.3 — a single corrupt section must not wipe its neighbours).
6. **UI-edit whitelist:** decide the `UserEditable` opt-in so the hub cannot write dev-config
   sections (Level 3.2.7).
7. **Data migration:** decide the legacy-store → per-component migration (Level 3.3.0) and the
   `configVersion` scheme.
8. **Gate:** decisions recorded in Level 3; no code. Phase 1 can then build the host with a known
   config contract.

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
   `ConfigFileFormat`, `ConfigLifecycleManager` (real `System.Text.Json`/`YamlDotNet` bodies —
   not stubs), `IOptions` binding + `AddYamlFile` provider (YAML behind the `.Yaml` extension).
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
2. Enable/raise NetAnalyzers CA2254/CA2017/CA1727 (and CA1848) in `.editorconfig`; fix
   ordinal/non-constant templates. (`Microsoft.Extensions.Logging.Analyzers` does not exist — do not
   add it.)
3. Add **`Xpleria.LightFrame.Observability`** (OpenTelemetry 1.19.1 + health checks 10.0.12):
   `ActivitySource`/`Meter`, `/health` via `LightFrameHealthCheck` (backed by
   `IApplicationContext`), OTLP export.
4. Add `Xpleria.LightFrame.Logging.Serilog` (`Serilog.Extensions.Hosting 10.0.0`) alongside the
   existing `AddLightFrameNLog`.
5. **Gate:** structured logs carry `TraceId`/`SpanId`; `/health` reflects real framework state;
   core packages have zero observability deps.

---

## Phase 5 — Web stack (Level 6)

**Goal:** minimal APIs + `System.Text.Json` SignalR + `MapStaticAssets`.

1. Re-type `WebModule`/`SelfHostModule`/`CloudModule` composition from `IApplicationBuilder` to
   `WebApplication` (keep the single `ConfigureAppInternal` point).
2. Drop `AddNewtonsoftJsonProtocol` + `SignalR.Protocols.NewtonsoftJson`; keep the wire contract
   via explicit `AddJsonProtocol` options (camelCase, named enums, ignore-null, UTC) and verify
   against the TypeScript client.
3. Replace `UseStaticFiles(EmbeddedFileProvider)` with `MapStaticAssets`; keep SPA fallback
   (`MapFallbackToFile`).
4. `SettingsHub`/`WebApplication` read settings through `IOptionsMonitor<TSettings>` and use the
   Phase 3 write path.
5. **Gate:** hubs reachable, SPA fallback + assets work, MVC/SignalR mappings carry over
   (`SignalRMapping<THub>`/`MvcRouteMapping` already target `IEndpointRouteBuilder`), and the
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
| 5 | Web stack (minimal APIs) | 6 | Medium | No (TS client coordinated) |
| 6 | Testing, packaging, CI | 8, 9 | Low | Yes |

**Compatibility during migration (corrected).** The earlier blanket promise ("existing consumers
keep compiling") contradicted Phase 2, which removes `OptionSet` from `IModule` and therefore breaks
every module using `CommandLineOptions`. At **0.1.x you are allowed to break**, and it is cheaper than
carrying a shim layer. State the policy per surface instead:

- **Shimmed (kept compiling, `[Obsolete]`):** `ServiceFactory.Run*` entry points, `Constants`,
  the legacy config store, Topshelf packages — cheap to keep and used directly in `Program.cs`.
- **Broken deliberately (documented in the changelog):** `IModule.CommandLineOptions` and anything
  else whose shim would be larger than the migration. Do not keep `NewtonsoftJson` compat machinery
  "just in case" unless a real consumer needs it; if none do, drop it rather than shipping it.
- The `NewtonsoftJson` compat package exists **only** to absorb the legacy store for consumers who
  have not migrated config; it is not a general serialization escape hatch.

---

## Final verification checklist

- [ ] net8.0 + net10.0 build green, Release `TreatWarningsAsErrors`, analyzers clean, no version-pin bug
      (per-TFM CPM conditions in place).
- [ ] Config root + write path decided **before** hosting (Phase 0.5); MLC used only as a pre-filter.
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