# LightFrame Modernization Guide

Rewrite of the LightFrame modernization documentation. This set is **grounded in the actual
codebase** (`Xpleria.LightFrame` solution on `master`), not a list of invented APIs. Each
document separates **Current state** (what the code really does today, verified) from
**Target state** (the recommended, state-of-the-art .NET modernization), then gives migration
steps and a verification checklist.

> **Status of this guide (Sept 2026).** The previous version of this guide described a largely
> fictional future state — fabricated types (`IConfigRoot`, `ConfigLifecycleManager`), packages
> that never existed (`Xpleria.LightFrame.Configuration/.Logging/.Hosting/.Observability`), and
> dependencies never referenced (`Serilog`, `OpenTelemetry`, `Scrutor`, `System.CommandLine`,
> `YamlDotNet`, health checks). It also carried stale .NET guidance (targeting
> `net8.0;net9.0`, treating `.NET 10` as a "preview"). This rewrite corrects all of it.

---

## Reference for the current code (read this first)

A detailed, verified transcription of the entire current API surface lives in:

- **`docs/LightFrame-CurrentState-Reference.md`** — interfaces, base classes, lifecycle,
  DI/assembly loading, service hosting, Web/SelfHost/Cloud/NLog, and config, each fact cited to
  its source file.

When a chapter says "current state," it summarizes that reference. Any disagreement with the
code is a bug in these docs — please report it.

---

## Documentation structure (read in order)

| Level | Document | Focus |
|-------|----------|-------|
| 0 | [00-Foundation.md](00-Foundation.md) | Project structure, SDK, Central Package Management, target frameworks, analyzers, pack/versioning |
| 1 | [01-Core-Abstractions.md](01-Core-Abstractions.md) | Core interfaces, element lifecycle, service contracts |
| 2 | [02-Dependency-Injection.md](02-Dependency-Injection.md) | Assembly discovery, module/plugin registration, `AssemblyLoadContext`, single-instance |
| 3 | [03-Configuration-System.md](03-Configuration-System.md) | Config store today + the target modular `IConfigRoot`/`IOptions` system (per `.NET-Config-System.md`) |
| 4 | [04-Logging.md](04-Logging.md) | `Microsoft.Extensions.Logging`, `LogFactory`/`LightFrameLogging.Configure`, NLog, Serilog |
| 5 | [05-Hosting.md](05-Hosting.md) | `ServiceFactory` today + generic host / Windows Services / Systemd / health checks target |
| 6 | [06-Web-Stack.md](06-Web-Stack.md) | `WebModule`, SignalR hubs, minimal APIs / `WebApplication` / static assets target |
| 7 | [07-Observability.md](07-Observability.md) | Structured logs, metrics, traces via OpenTelemetry, health-check reporting |
| 8 | [08-Testing.md](08-Testing.md) | xUnit, coverlet, Testcontainers, `WebApplicationFactory`, contract/unit/integration tests |
| 9 | [09-Packaging.md](09-Packaging.md) | Package split, versioning (GitVersion), SourceLink, signing, CI/CD |
| 10 | [10-Migration-Guide.md](10-Migration-Guide.md) | Ordered, phase-by-phase migration path for existing consumers |

---

## Guiding principles

1. **Grounded, not aspirational.** Every "current" claim must match the source. Target
   suggestions are prescriptive but never presented as if they already ship.
2. **Minimal core dependencies.** The core and abstractions packages stay lean. Heavy or
   optional capability (NLog, Serilog, observability) lives in extension packages. Additional
   configuration formats are future extensions, not currently supported.
3. **Modern .NET patterns.** `Microsoft.Extensions.Hosting` (generic host), `IConfiguration`
   + `IOptions`/`IOptionsMonitor` for reload, `System.Text.Json` by default,
   `System.CommandLine` for CLI, `AssemblyLoadContext` for loadable plugin contexts.
   Newtonsoft.Json and Topshelf are kept only as **compatibility** surface and are marked
   obsolete.
4. **Current (LTS) .NET.** As of Sept 2026: **.NET 10 is the active LTS** and the primary
   target; .NET 8 is kept as a compatibility LTS until it leaves support (Nov 2026). EOL TFMs
   (`net6.0`, `net7.0`, `net9.0`) are dropped.
5. **Trim/AOT aware.** Replace `Assembly.LoadFrom` + `GetTypes()` and
   `AppDomain.AssemblyResolve` with isolation-friendly alternatives so trimming and NativeAOT
   do not break discovery.
6. **Opt-in complexity.** Consumers opt into hosting, web, cloud, logging providers, and
   observability by referencing the matching package — core keeps working standalone.

---

## Target package layout (single source of truth)

This corrects the previous guide, which listed packages that never existed. The product is 9
real projects; the goal is to keep that set and modernize it (optionally splitting the config
layer out) rather than inventing a parallel `Configuration`/`Logging`/`Hosting`/`Observability`
suite.

| Package (product) | Kind | Notes / target |
|-------------------|------|----------------|
| `Xpleria.LightFrame.Abstractions` | Core | Interfaces + contracts only. Keep leveraging `Microsoft.Extensions.*` abstractions. |
| `Xpleria.LightFrame` | Core | `BaseApplication` / `BaseModule` / `ServiceFactory` / config store / logging. Drop `Mono.Options` and static `Constants`; host on `Microsoft.Extensions.Hosting`. |
| `Xpleria.LightFrame.Web` | Core | ASP.NET Core + SignalR. Migrate `IApplicationBuilder`/`UseEndpoints` to minimal-API `WebApplication`; migrate hub protocol to `System.Text.Json`. |
| `Xpleria.LightFrame.Web.Abstractions` | Core | Web contracts (`IWebModule`, `ISelfHostApplication`, CORS/SignalR/Mvc mappings). |
| `Xpleria.LightFrame.SelfHost` | Core | Generic host + `AddWindowsService`/`AddSystemd`; supersedes Topshelf. |
| `Xpleria.LightFrame.Cloud` | Core | Cloud-hosted runtime (generic host). |
| `Xpleria.LightFrame.NLog` | Extension | NLog provider (`NLog.Extensions.Logging`), modern builder-extension API. |
| `Xpleria.LightFrame.Topshelf` | Extension (legacy) | Topshelf integration — **mark `[Obsolete]`**, keep only for compat. |
| `Xpleria.LightFrame.SelfHost.Topshelf` | Extension (legacy) | Topshelf self-host — **mark `[Obsolete]`**, keep only for compat. |

**Planned extensions (new, opt-in):** `Xpleria.LightFrame.Configuration` (modular
`IConfigRoot`/`IOptions` layer per Level 3), `Xpleria.LightFrame.Logging.Serilog` (Serilog provider),
`Xpleria.LightFrame.Observability` (OpenTelemetry + health checks),
`Xpleria.LightFrame.NewtonsoftJson` (compat serialization only).

**Deferred:** `Xpleria.LightFrame.Configuration.Yaml` is not in the planned package set. The public
`ConfigFileFormat` enum exposes JSON only; its extension contract will be revisited before 1.0.

---

## Verified version baseline (Sept 29, 2026)

Gathered from the NuGet feed; use these as the starting point and let Central Package
Management / Dependabot track forward.

| Area | Package | Baseline version |
|------|---------|------------------|
| SDK | .NET SDK | **10.0.400** (installed) |
| TFMs | `TargetFrameworks` | `net8.0;net10.0` (drop net6/net7/net9) |
| Framework | `Microsoft.Extensions.*` (net10.0) | `10.0.12` (all packages) |
| Framework | `Microsoft.Extensions.*` (net8.0) | per-package: `.Configuration`/`.Options.ConfigurationExtensions` `8.0.0`; `.DependencyInjection`/`.Logging`/`.Hosting` `8.0.1`; `.Diagnostics.HealthChecks` `8.0.31` |
| Hosting/health | `Microsoft.Extensions.Diagnostics.HealthChecks` | `10.0.12` |
| DI scanning | `Scrutor` | `7.0.0` |
| CLI | `System.CommandLine` | `2.0.12` |
| Serialization | `System.Text.Json` | inbox (no package needed) |
| YAML | — | Deferred; no package or enum member. Revisit the `ConfigFileFormat` extension contract before 1.0. |
| Logging provider | `NLog.Extensions.Logging` | `6.2.1` |
| Logging provider | `Serilog.Extensions.Hosting` | `10.0.0` |
| Observability | OpenTelemetry / Exporter.OTLP / Extensions.Hosting | `1.19.1` |
| Tests | `xunit.v3` | `4.0.1` |
| Tests | `Microsoft.NET.Test.Sdk` | `17.14.1` |
| Tests | `coverlet.collector` / `coverlet.msbuild` | `6.0.4` |
| Tests (integration) | `Testcontainers` | `4.15.0` |
| Tests (web) | `Microsoft.AspNetCore.Mvc.Testing` | `10.0.12` |
| Analyzers | `Meziantou.Analyzer` | `3.0.290` |
| Analyzers | `Roslynator.Analyzers` | `5.0.0` |
| Analyzers | `SonarAnalyzer.CSharp` | `10.35.0` |
| Analyzers (inbox) | `Microsoft.CodeAnalysis.NetAnalyzers` | `10.0.400` |

> **Removed from baseline:** `StyleCop.Analyzers 1.2.0-beta.556` (unmaintained 2021 beta —
> replace), `Mono.Options 6.12.0.148` (replace with `System.CommandLine`), `Newtonsoft.Json
> 13.0.1` (migrate to `System.Text.Json`; keep only in a compat package), `Topshelf 4.3.0`
> (obsolete — generic host instead). The repo's `MicrosoftFrameworkPkgVer=8.0.0` for BOTH
> `net9.0` and `net10.0` is a version-pin bug fixed by per-TFM CPM pinning (Level 0).

---

## Reading order

Start at **00-Foundation.md** (build + TFMs + CPM) and progress sequentially. Level 1–2 rewrite
abstractions and DI; Level 3 reworks configuration per the approved `.NET-Config-System.md`
spec; Levels 4–7 modernize logging/hosting/web/observability; Level 8 covers testing; Level 9
packaging/CI; Level 10 gives the ordered migration. Each document assumes knowledge from the
previous ones.

---

## Reviewer response (Sept 2026)

An external review of this guide raised a set of issues; all were addressed in-place. Summary of
what changed and why:

**Design gaps closed**

| Issue | Resolution |
|-------|-----------|
| Settings write path / schema / partial updates never specified | New **3.2.7** — `SettingsHub` write path, `PopulateObject` replacement (JsonNode merge vs full replace), schema source. |
| No data migration for existing assembly-qualified-name-keyed config files | New **3.3.0** — legacy-store → per-component migrator, robust key matching, idempotency, `configVersion`. |
| Collapsed `IModule` contradicts the README (optional plugins, no mandatory components) | **1.2** rewritten: `ShutdownAsync` stays on `IFirstClassElement`, `IPlugin` keeps `DisableAsync`, components/plugins remain optional; decision to **keep** the generic hierarchy recorded. |
| Per-module DI isolation not protected | **2.2.B** — keyed services are *not* isolation; the per-module `ServiceProvider` must be preserved. |
| Spec's "same relative path → merged" dropped | New **3.2.8** — section-per-component merge rule + conflict policy. |
| Blanket compat promise contradicts Phase 2 | **10** — per-surface shim/break policy; breaking changes allowed at 0.1.x. |

**Code samples corrected**

| Sample | Fix |
|--------|-----|
| Single-instance mutex | Replaced with a file lock; thread-affinity warning (refined in round 2 — per-instance lock, `Semaphore` dropped). |
| `MetadataLoadContext` discovery | Superseded in round 2: MLC **dropped**; one real load + `ReflectionTypeLoadException` handling. |
| `ModuleLoadContext` | Defers `Abstractions`/`Microsoft.Extensions.*` to the default context; `.deps.json` constraint noted (refined in round 2). |
| Config binding | No mid-startup `BuildServiceProvider`; `AddOptions(Type)` removed; typed helper + reflection fallback. |
| `ApplicationHostedService` | `IHostedService.StartAsync` (deterministic readiness) instead of `BackgroundService.ExecuteAsync`. |
| `System.CommandLine` | `SetAction`/`Options.Add`/`ParseResult.GetValue` (2.0 API). |
| `Microsoft.Extensions.Logging.Analyzers` | Removed — the package does not exist; use NetAnalyzers CA2254/CA2017/CA1727. |
| CPM per-TFM versions | Concrete conditional `ItemGroup`s with verified per-package net8 versions. |

**Current-code bugs (the review's "fix now" items)** — recorded in **2.1.1** and fixed in
`src/Xpleria.LightFrame/DependencyInjection/DefaultConfiguration.cs`: the `Dependencies` leaf-name
comparison and the early `return` that skipped the per-module scan.

**Verification limits lifted.** The reviewer could not see `build/` or `test/`; both exist in the
repo and the Level 0/8 current-state claims were re-checked against them (`build/common.props`,
`common.prod.props`, `common.test.props` match). All NuGet baselines were checked against the live
feed: `System.CommandLine 2.0.12`, `Scrutor 7.0.0`, `xunit.v3 4.0.1`,
`Testcontainers 4.15.0`, `NLog.Extensions.Logging 6.2.1`, `Serilog.Extensions.Hosting 10.0.0`,
`OpenTelemetry 1.19.1`, `Meziantou.Analyzer 3.0.290`, `Roslynator.Analyzers 5.0.0`,
`SonarAnalyzer.CSharp 10.35.0` all resolve. The one correction: the net8 `Microsoft.Extensions.*`
versions are **per-package** (see the baseline table above), not a uniform `8.0.31`.

---

## Second review response (round 2)

A follow-up review found the deeper integration issues. All addressed:

| Issue | Resolution |
|-------|-----------|
| Config discovery collides with per-module DI isolation — module/plugin `IComponentConfig`s never reach the host's descriptors, and host-bound options aren't visible in a module provider | New **3.2.9** — the bridge: host-tier declaration (recommended) or module-tier configuration, plus the one-writer, no-cross-container-options, and discovery-order consequences. Added to Phase 0.5 as a required pre-Phase-1 decision. |
| Shared-file repair can destroy data (single `SettingsType` quarantine wipes sibling sections) | **3.2.3** rewritten — validation and repair are **per section**; whole-file quarantine only when the document itself is unparseable. `EnsureValidConfigFile` now takes the path's owners. |
| `Semaphore` isn't portable (Unix); `createdNew` ignored; lock in `AppContext.BaseDirectory` blocks distinct instances and can be read-only | **5.2** rewritten — a **per-instance file lock** in a writable machine-scoped dir; `createdNew` shown for the named-mutex alternative; named `Semaphore` dropped. |
| Bigger issue: `StartAsync => InitAsync` can deadlock if a module's init needs the server | Explicit deadlock note + a required test (Level 5.2, 5.4, 8.2, Phase 1 gate). |
| Phase 1 / Level 8 still said "mutex", "named `Mutex`", "`BackgroundService` adapter" | Updated to per-instance file lock and `IHostedService` (Level 10 Phase 1; Level 8 hosting bullet). |
| `PathAssemblyResolver` alone throws (needs the core assembly); MLC now buys little | **2.2.A** — **`MetadataLoadContext` dropped**; use one real load with `ReflectionTypeLoadException`/`e.Types.Where(t => t != null)` and log skips. Removed from Phase 2 and the package baseline. |
| `ModuleLoadContext` defers *all* `System.*`/`Microsoft.Extensions.*` to default — a plugin's own package/version fails | **2.2.C** — a tight `_shared` contract allow-list, then **default-context-first with a plugin-folder fallback**. |
| TFM table didn't explain net8-kept vs net9-dropped | **0.2** — consumer reach (net8 is the LTS consumers are on), plus a caveat that net8 EOL lands before Phases 0–6 finish, so it is a temporary compat TFM. |
| `IModule<TComponent>` sketch dropped its `: IModule` base; `IList`→`IReadOnlyList` unremarked | **1.2** — generic interface now derives `: IModule` (noted as a change from today); the `IList`→`IReadOnlyList` break is called out for the changelog. |
| Hub needs a whitelist of UI-editable components | **3.2.7** item 4 + `IComponentConfig.UserEditable` (default false). |
| `JsonNode` merge needs array/null semantics | **3.2.7** item 1 — arrays replace wholesale (matches Newtonsoft), `null` is a no-op (matches the legacy `NullValueHandling.Ignore`), type mismatch rejects the whole update. |
| Journal still claimed the `Constants` refactor is done | **Already fixed in round 1** — `docs/internal/journal.md` now marks it `[ ]` "not done yet" (the reviewer's copy predated that edit). |

---

## Third review response (round 3)

| Issue | Resolution |
|-------|-----------|
| Scan-registered `IComponentConfig`s are silently ignored (`AddSingleton(type, implType)` leaves `ImplementationInstance` null, which 3.2.4(b) read) | **3.2.9(a)** now requires the scan to **instantiate and register the instance** for configs; **3.2.4(b)** reads `ImplementationInstance` *or* materialises an `ImplementationType`, and **fails fast** on factory-registered configs. |
| A **missing** section was treated as corruption (a new component would quarantine + repair the file) | **3.2.3** — sections are classified **Absent / Valid / Unbindable**; absent gets defaults silently, only unbindable (present-but-can't-bind) triggers quarantine. |
| Grouping by `RelativePath` ignored `Format`, so a JSON and a future-format owner of one path merged wrongly | **3.2.3 / 3.2.4 / 3.2.8** — identity is now **`(RelativePath, Format)`**; `Format` is part of the identity and conflicts are `(path, format, section)`. |
| Lock file: `Path.GetTempPath()` is per-user (not machine-scoped); `AppName` undefined; `catch (IOException)` misreports any I/O failure as contention | **5.2** — a `MachineScopedDir()` helper (`ProgramData` / writable `/var/run`), a defined `appName`, and an `IsSharingViolation` filter (`ERROR_SHARING_VIOLATION` on Windows; message-based on Unix) with a separate branch for real I/O errors; ACL caveat added. |
| 3.2.9 referenced a "write lock (Level 3.2.7)" that 3.2.7 never defined | **3.2.7** item 3 now **defines** the lock (per-path `SemaphoreSlim` in-process / OS file lock cross-process, held across the whole read-modify-write). |
| 3.2.7 didn't say the merged document is validated before writing | **3.2.7** item 3 — re-validate against `SettingsType` after merging; that is how "type mismatch rejects the update" is enforced. |
| Stale text: Level 10 checklist "MLC used only as a pre-filter"; Level 2 "Even then it only pre-filters" | Both rewritten — the Level 2 bullet is now a further *reason not to use* MLC, and the checklist references the lifecycle moments instead. |
| **Bigger:** initialization is split across two moments and never named; module init both produces the web pipeline's inputs and runs after the pipeline exists | New **1.2.1** names the moments (compose / pipeline / start — refined to three in round 4, below) and new **5.2.1** decides **web-server ownership**: (1) host-owned `GenericWebHostService` (recommended, where the deadlock test applies) vs (2) module-owned (`webHostStartedTcs`, today's `SelfHostModule`, where it does not). Wired through Level 6, Level 8, Phase 0.5/1/5, and the checklists. |

---

## Fourth review response (round 4)

| Issue | Resolution |
|-------|-----------|
| The 3.2.4(b) fail-fast could never fire — `configs` kept the `null`s, so `total − configs.Count` was always 0, and the later `GroupBy` would throw `NullReferenceException` | Fixed: nulls are **counted directly** (`resolved.Any(c => c is null)`) and a separate non-null `configs` list is built after the check. |
| There are **three** moments, not two — the Level 6 sample maps endpoints on the built `WebApplication` | **1.2.1** retitled to name the moments explicitly, with the pipeline moment (`ConfigureAppInternal` on the built `WebApplication`) called out; 5.2.1, 6.2.A, Phase 0.5/5, and the checklists updated. **Superseded by round 6**: it is now **four** moments (compose → load → pipeline → start) and the rule is "known before the pipeline is built", not "during compose". |
| `FileOptions.DeleteOnClose` lets one instance unlink the lock file another holds; a third then locks a fresh file → two instances run on Unix | `DeleteOnClose` **removed**; a stale, empty lock file is harmless because liveness comes from holding the lock, not from the file existing. |
| Unix `IsSharingViolation` matched any message containing "locked" | Tightened to `ERROR_SHARING_VIOLATION` **or** the specific `"being used by another process"` wording; unmatched `IOException`s fall through to the real-error branch. |
| The named `Mutex` was called "Windows-only" | Corrected: named `Mutex` **works on Unix** in modern .NET (only named `Semaphore` throws `PlatformNotSupportedException` — verified in `Semaphore.Unix.cs`). The reasons to prefer the file lock are now stated as thread-affinity, `Global\` privileges, and named handles being session-scoped by default. |
| `ToConfig` materialises a **second** instance for type-registered configs | Noted next to the "stateless metadata" rule, with the fix (register the instance) for any config that ever needs state or constructor dependencies. |

---

## Fifth review response (round 5)

| Issue | Resolution |
|-------|-----------|
| "Declare in compose" was a rename, not a mechanism — `ConfigureModule()` runs inside `InitAsync`, after `Build()`, and `ConfigureAppInternal` iterates the plugin set populated during init | New **6.2.0** picks the mechanism: **split the existing load/init boundary** — compose *loads* (instantiates modules/plugins, runs `ConfigureSettings`/`ConfigurePlugin`) and start *initializes*. Documented with the verified call order from `BaseModule<TComponent,TPlugin>.InitAsync`, the two-way split of `ConfigureModule()`, and why the alternative (`IWebDeclaration`) is a needless break. |
| Nothing said what happens to plugin web-path conflict detection | **6.2.0** — conflicts are resolved **before** any endpoint is mapped; load order is the tiebreak but must first be made **deterministic** (directory enumeration order is not guaranteed), excluded plugins must be visible in health/status, and the policy (fail-fast default, first-wins escape hatch) is a Phase 0.5 decision. |
| Nothing said what happens when a plugin is disabled while its endpoints are mapped | **6.2.0** — **mappings are static, availability is dynamic; `DisableAsync` never unmaps.** A per-endpoint gate returns 404 for a disabled owner; rebuilding the pipeline is rejected. Cross-referenced from Level 1 next to `IPlugin.DisableAsync` and tested in Level 8. |
| Host-owned serving may undo per-module DI isolation — today controllers/hubs resolve from the module's own web-host container | New **2.2.D** states the verified today-behaviour (`ConfigureServicesInternal` → `SelfHost.RunAsync` builds its own `HostBuilder`) and decides: **controllers and hubs are served by the host container**; module-scoped registration is for module internals only. Records the isolation loss as **deliberate**, adds an explicit load-time publish step for web-facing services, and keeps model (2) through Phase 1 so it is not forced early. |

---

## Sixth review response (round 6)

| Issue | Resolution |
|-------|-----------|
| **You cannot instantiate modules at compose** — `BaseModule` ctors take `IServiceProvider`/`ILogger`, `LoadAllPlugins` resolves `ApplicationContext.ServiceProvider`, and an interim provider is the 3.2.4 anti-pattern | **6.2.0 rewritten and retitled.** The rule is now **"known before the pipeline is built"**, not "before `Build()`". Service-side pieces (CORS/MVC parts/SignalR options) are registered pre-`Build()` with **deferred** options (`AddOptions<CorsOptions>().Configure<…>`, `PostConfigure<MvcOptions>`, runtime `ApplicationPartManager`); load (`ConfigureSettings`/`ConfigurePlugin`/conflicts) moves to right after `Build()`, before `ConfigureAppInternal`. **No constructor change, no interim provider.** `ConfigureSettings` can now read `IConfiguration` *and* `IOptions`; the timing change is recorded as a consumer-facing breaking change in Level 10. Level 1.2.1 is now **four moments** (compose → load → pipeline → start). |
| The per-endpoint gate doesn't cover MVC, hubs, or static files | **6.2.0** — replaced with **owner metadata on each endpoint + one gating middleware after `UseRouting` returning 404** (uniform across MVC, hubs, minimal endpoints, mapped static assets). Also states the **open-SignalR-connection** decision explicitly (abort a tracked connection vs persist until reconnect) instead of leaving negotiate-only gating implied. |
| Forwarding module services creates duplicate singletons | **2.2.D** — forwarding uses **delegating factories** (`AddSingleton<IMyService>(sp => moduleProvider.GetRequiredService<IMyService>())`), never re-registration; lazy resolution is safe because requests arrive after init. |
| `MapStaticAssets` "works with embedded/`WebRoot` assets" was wrong | **Verified against the ASP.NET Core docs and corrected (6.2.C).** `MapStaticAssets` serves **build-time-discovered** static web assets from the SDK manifest; `EmbeddedFileProvider` content is not in it. Keep `UseStaticFiles` + `EmbeddedFileProvider`; `MapStaticAssets` is additive for the host app's own build assets only. Claim retracted in 6.1, 6.2.C, 6.3 and the checklist; Phase 5's goal no longer says `MapStaticAssets`. |
| Phase 0.5 had grown to 11 decisions, including web items that don't block Phase 1 | Phase 0.5 is back to **config + hosting only (9 items)**, with an explicit note deferring the web decisions. New **Phase 5.0 — Web design gate** holds the four web decisions (mechanism split, conflict policy, disable semantics, container ownership). |

---

## Seventh review response (round 7)

| Issue | Resolution |
|-------|-----------|
| Should `ConfigureSelfHostSettings` stay whole? | **Yes — kept whole** (agreed with the review). Added a 5.2.1 table showing where each setting is consumed under model (1): `EnableFrameworkHubs` in the pipeline moment (set at load), `Url` via `app.Urls.Add(...)` after `Build()`, `ConfigureKestrel` via a deferred `IConfigureOptions<KestrelServerOptions>`, `LaunchBrowser`/`BrowserTitle` read late as today. Only `ConfigureHost` cannot move. |
| `ConfigureHost(IWebHostBuilder)` cannot move under model (1) | Stated as a **real breaking change** in 5.2.1 with a replacement (a pre-`Build()` application/entry-level hook or an assembly-level registration), and added to Level 10's **"broken deliberately"** list. Fail loudly by removing the member rather than leaving a dead override. |
| The load step needs a lifecycle contract — `InitAsync` is `sealed` and load lives inside it | New **1.2.2**: `ILoadableElement { IsLoaded; LoadAsync(ct); }`, `IModule : IFirstClassElement, ILoadableElement`, idempotent `LoadAsync`, and **`InitAsync` self-loads when nothing else did** — so model (2) is unchanged through Phases 1–4 and model (1) loads before the pipeline. Checklist item 1.4 reworded (it no longer claims the lifecycle is "unchanged"). **Refined in round 8:** "additive" holds only with **default interface members**, and idempotence is a single-flight cached `Task`, not a bool. |
| Turn the silent breaks into loud failures | **6.2.0** adds both guards, with a warning that the obvious version is wrong: `GetLoadedComponents()`/`GetLoadedPlugins()` must **not** throw in the loaded state, because `ConfigureAppInternal` legitimately enumerates them in the pipeline moment. So guard the **declaration source** (throws if read before load completes — prevents cached empty `CorsOptions`) and the **elements** (state-dependent members throw pre-init, following the existing `"Cannot init module before setting service provider"` pattern). Tested in Level 8. |
| Stale wording: "the pipeline is composed once, at compose" | Fixed — now "built once, in the **pipeline moment** (1.2.1), and never rebuilt". |

---

## Eighth review response (round 8)

| Issue | Resolution |
|-------|-----------|
| "Additive, safe default" is only true with default implementations | **1.2.2** now ships **default interface members** (`IsLoaded => true`, `LoadAsync => Task.CompletedTask`) on `ILoadableElement`, applied to both `IModule` and `IApplication`, with an explicit warning that *without* them this is a breaking change for direct implementers — and the `module is ILoadableElement` alternative named. The DIM caveat (callable only through the interface) is noted and satisfied by the orchestration path. Level 10's "Added" bullet now says "provided the defaults ship". |
| Idempotence and failure need specification | **1.2.2** — idempotence is a **single-flight cached `Task`** (`_loadTask ??= LoadCoreAsync(ct)` under a lock), not an `IsLoaded` bool, because the bool races when `InitAsync` and `LoadAsync` overlap. A **failed load aborts startup and is never retried** (the faulted task is cached, so callers observe the same exception rather than re-running into a partially filled `LoadedPluginsList`). Also fixed 1.2.1: the load moment is no longer called "synchronous, no I/O" — it must *run to completion before the pipeline is built*, and callers must not depend on it completing inline. |
| Element guard #2 is partial but the text implied more | **6.2.0** now says plainly that a base class can only guard members **it declares** — a consumer's own `TComponent` state is invisible to it and still fails silently. The Level 10 changelog entry is kept *alongside* the guard rather than replaced by it, and Level 8 gets an explicit test asserting the uncaught case (consumer subclass member returns its default), so the limitation is recorded as fact. |
| 5.2.1: guard the Kestrel options source too; state `Listen` vs `app.Urls` precedence | Both added. The deferred `KestrelServerOptions` source gets the same "throws if read before load completes" guard (early resolution caches empty options and the symptom is binding to the wrong addresses). Precedence stated and **verified in the Kestrel endpoints docs**: "When both the `Listen` and `UseUrls` APIs are used simultaneously, the `Listen` endpoints override the `UseUrls` endpoints" — so `ConfigureKestrel` calling `Listen` wins over `Url`, matching today. |
| `MapStaticAssets`: do the throwaway-app check | Added as **Phase 5.0 task 0** — build a throwaway app with an `EmbeddedFileProvider` mount plus `MapStaticAssets()` and request an embedded asset, before any other static-asset decision. 6.2.C now flags the conclusion as **pending empirical confirmation**. |

---

## Ninth review response (round 9) — scanner findings

Verified each finding against the code and the build before changing anything.

| Finding | Verification | Resolution |
|---------|--------------|-----------|
| Neither scanner fix has a regression test | **Confirmed.** Only test file is `ConstantsTests.cs` (3 tests); `dotnet test` passes 3/3. Both fixes are unprotected. | Adopted as **Phase 0 item 0 — the first commit**. Level **8.C** gets the full spec (temp layout `Modules/{m}/Dependencies` with **no** `Modules/Plugins`; assert `Dependencies` is not scanned *and* the per-module scan still runs; leaf-name comparison is case-insensitive; both tests must be shown to **fail against the pre-fix code**; happy-path assert so the test cannot pass by registering nothing). Also in Level 2.3 step 1, the 2.4 checklist, and the journal. |
| "the test csproj is a bare `ProjectReference` that relies entirely on the missing `build/common.test.props`" | **Not accurate.** `build/common.test.props` **exists** (48 lines) and *is* imported — via `test/Directory.build.props` → `GetDirectoryNameOfFileAbove(…, 'Xpleria.LightFrame.slnx')\build\common.test.props`. xunit/test-SDK resolve and `dotnet test` runs. The csproj is bare because the props supply everything. | Recorded the correction rather than the claim. The *substance* produced one real defect and one non-issue, now in **Phase 0 item 5**: (a) the shim is named **`Directory.build.props`** (lowercase `b`) and only resolves on case-insensitive Windows — CI is Linux, so the import is fragile; (b) `IsTestProject` is set only for project names ending `.UnitTest`, but this project is `Xpleria.LightFrame.Tests` — ***corrected in round 12: not a defect.*** `Microsoft.NET.Test.Sdk` already sets `IsTestProject=true` unconditionally, and the project reports `true` today, so the props condition is dead code and the rename is cosmetic. Deleting the shims (Phase 0 item 5) must not happen before the root `Directory.Build.props` replaces them, or the test project loses its framework. CI's `dotnet/core/sdk:3.1` image and `jb inspectcode *.sln` (repo has `.slnx`) flagged as stale. |
| `ScanRegistrations` still swallows everything | **Confirmed.** `catch { /* ignore bad assemblies */ }` per DLL; one `GetTypes()` call, so a `ReflectionTypeLoadException` drops every valid type in that assembly. | **2.1.1 #3** — log the assembly path and reason at warning; ties to the existing logging requirement in 2.2.A. **2.1.1 #4** — the `e.Types` filtering that 2.2.A already specifies. |
| The base-directory scan is heavy; apply the shared-assembly filter to the scan | **Confirmed.** `AddModulesAndPlugins` scans `AppContext.BaseDirectory` three times (`IModule`, `IPlugin`, `IComponent`) and calls `GetTypes()` on every `*.dll`. | Recorded in **2.1.1 #4** as existing behavior (not a plan error) with the fix: apply the **2.2.C shared-assembly rule** to the scan too, not just the module load context. Added to 2.3 step 3 and the 2.4 checklist. |

---

## Tenth review response (round 10) — scanner test fixtures

Both points verified before writing them in.

| Finding | Verification | Resolution |
|---------|--------------|-----------|
| Copying one fixture assembly into several folders won't work — `Assembly.LoadFrom` returns the already-loaded assembly for the same identity | **Verified** (by the author during this review, on net10.0). Built `Fixture.Module`, copied the DLL to `A/` and `B/`, called `LoadFrom` on each: `ReferenceEquals` **True**, `Marker` type `ReferenceEquals` **True**, and `B.Location` reported **A's path**. One identity ⇒ one assembly ⇒ a buggy scan still sees the type and the test passes. *The probe is not checked into the repo, so this cannot be re-derived from the repo alone — the reviewer is not expected to reproduce it.* | **Level 8.C** rewritten. Primary approach: a **loader seam** — make the assembly source injectable (`Func<string, Assembly>`/`IAssemblySource`) and assert the **set of paths the scan attempts**, which is what the two bugs are actually about; no fixtures, immune to identity caching, and it doubles as the seam the Level 2 rewrite needs (2.2.C), letting the 2.1.1 #4 base-directory filter be tested directly. Fallback for end-to-end registration assertions: **per-folder distinct identities** — separate tiny fixture projects, or `PersistedAssemblyBuilder` (net9+, test TFM is net10.0). Never one DLL copied to several paths. Added as an explicit deliverable in 2.3 step 3. |
| The tests mutate the static `Constants`, and `ConstantsTests` already does — put both in one xUnit `[Collection]` | **Confirmed.** `ConstantsTests` calls `Constants.ResetForTests()`/`Initialize`; xUnit parallelizes by **collection**, and collections default to one per class, so a second class touching `Constants` races it. | **Level 8.C** gains an *Isolation* bullet: the scanner tests and `ConstantsTests` share **one `[Collection("Constants")]`** (with `[CollectionDefinition(DisableParallelization = true)]` if enforced), and that collection is the documented home for any test touching `Constants` until Phase 3 removes the need. Repeated in the Phase 0 item 0 summary. |

---

## Eleventh review response (round 11) — examples in CI, fixture placement

Both suggestions adopted, after checking the current state.

| Suggestion | What I found | Resolution |
|-----------|--------------|-----------|
| Put the examples where CI builds them, so a broken example fails the build | The `.slnx` **already** lists all six `examples/*` projects, and a solution build at SDK 10.0.400 succeeds clean (0 warnings, 0 errors) including them — **verified** by the author during this review. *Not reproducible from the repo alone (the build output is not checked in).* The rot risk is real for a different reason: the pipeline **cannot run at all** (`dotnet/core/sdk:3.1` can't parse `.slnx` or build `net8.0;net10.0`, and `jb inspectcode` targets a `.sln` that does not exist). Also: `examples/` sits outside the props chain entirely (no root `Directory.Build.props`, no `examples/Directory.Build.props`) — **verified** — so examples get no analyzers and no warnings-as-errors. | **Superseded by round 12.** Round 11 put examples under the umbrella; round 12 reverses that (Examples policy). What survives: new **Phase 0 item 6** — CI builds and tests the **solution** so examples are covered and a broken example fails the build; packaging moves off `GeneratePackageOnBuild` to an explicit `dotnet pack` step (a Release build currently packs and copies to `outputs/packages`); `dotnet test` fails the build on failure. Gate renumbered to item 7. |
| Keep the legacy-store fixture under `test/`, not `examples/` | The plan had no fixture-placement rule for *projects*; 8.E covered only config fixtures. | New **8.F — Fixture placement**, with the reasoning: the legacy store is *deliberately* wrong (assembly-qualified-name keys), so under `examples/` it reads as a bug and gets "fixed", destroying the migration test's premise; the scanner fixtures are deliberately broken assemblies and cannot live in a build that must stay green for readers. Cross-referenced from **3.3.0 step 5** and **8.3**. Note the distinction recorded: fixtures are still built by CI (so they cannot rot) but as `test/` content, not as samples. |

Also corrected in Phase 0 item 2, from reading the props: `common.prod.props` sets **five** TFMs
(`net6.0;net7.0;net8.0;net9.0;net10.0`) for every `src` library — two of them long EOL — and examples
set their own `net8.0`.

---

## Twelfth review response (round 12) — examples policy, ordering, classification

Documentation-only round (`10-Migration-Guide.md`, `08-Testing.md`, `02-Dependency-Injection.md`,
`01-Core-Abstractions.md`, `03-Configuration-System.md`, this file). No source, props, CI or test files
touched.

| Finding | Verification | Resolution |
|---------|--------------|-----------|
| **New examples policy supersedes round 11's examples handling** | n/a (owner decision) | New **"Examples policy"** section in `10-Migration-Guide.md` before Phase 0: compilation-only goal (`dotnet build Xpleria.LightFrame.slnx` including all `examples/*`); smallest change that compiles; record each edit; shimmed items need no example edit, broken-deliberately items need the minimal edit **plus a before/after snippet**; examples stay **outside** the umbrella (own `net8.0`, no analyzers, no warnings-as-errors). Exit gates, the Phase 0 gate (item 7) and the final checklist now scope warnings-as-errors to `src/`+`test/`. **The reversal is recorded explicitly** — round 11 said "examples under the root props umbrella"; round 12 reverses it, with the reasons (old examples use APIs the plan changes; warnings-as-errors + multi-TFM on them is scope creep). |
| Phase 0 item 6 / item 1 (examples + root props) | Round-11 wording contradicted the new policy | **Removed** the "put `examples/` under the same umbrella as `src/`" bullet and replaced it with the exemption statement. **Replaced** the `/examples/Console/` bullet with **"drop the empty solution folder"** (no new example is added). Phase 0 item 2 now says examples are *intentionally* outside the props chain. **Added to item 1:** an `examples/Directory.Build.props` that does **not** import the parent and sets `IsPackable=false`; it keeps examples outside the shared build-props chain while root `Directory.Packages.props` keeps CPM enabled. The six current example projects contain no `PackageReference`, and no `examples/Directory.Packages.props` exists; if an example later adds one, its version belongs in the root central file. |
| Original "new examples" scenarios are fixtures, not examples | n/a | One sentence + list added under **8.F**: two components sharing a relative path, a `UserEditable` vs non-editable component, a corrupt section, a plugin with a private dependency version, a plugin web-path conflict, a disabled-plugin 404 — all are **`test/` fixtures**, each mapped to the section that specifies it. |
| **Phase 0 item 0 ordering contradiction** | Confirmed by reading the plan: the preferred 8.C approach needs an injectable assembly source (a change to the code under test), and the pre-fix code has no seam — so the test cannot precede the seam | Item 0, 8.C and 2.3 step 3 now state the order: **(1)** behavior-preserving commit adding the seam, **(2)** tests written and shown **failing** against the buggy logic (the fixes already exist, so demonstrate by temporarily reverting — e.g. `git stash`), **(3)** fixes re-applied, tests pass. 8.C also notes the scan enumerates the **real** file system, so the temp tree needs **empty placeholder `*.dll` files**. The "no de-static prerequisite" claim is now qualified: **no `Constants` de-static prerequisite — the seam is the prerequisite**. |
| **`ElementConfig` family classification** | Verified in the repo: `ExampleSelfHostModule` overrides `IElementConfig ElementConfig` with `new ComponentConfig<ExampleDevConfig, EmptyJsonConfig>()`; `ExampleDevConfig : JsonConfig`; `BaseElement` defaults `ElementConfig` to `ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>` | New **Level 1.2.3** with a per-item table and the recommended default (**all broken deliberately**, owner may override): `IElementConfig` (the dev/user pair → two `IComponentConfig`s), `ComponentConfig<,>`, `JsonConfig` (Newtonsoft-based, which Level 10 refuses to shim), and the `IElement.ElementConfig` property (**dropped**, not a type). Includes a **before/after snippet from the real consumer** and notes the incidental `ConfigParameter { get; }` → `{ get; init; }` bindability fix. Mirrored in **Level 3.3.1 step 9** and added to Level 10's broken-deliberately list, Level 1.3, and the 02/08/10 checklists. |
| **`IsTestProject` claim resolved (not merely softened)** | **Verified during this review:** `Microsoft.NET.Test.Sdk` sets `<IsTestProject>true</IsTestProject>` unconditionally in its own props, and `dotnet msbuild -getProperty:IsTestProject` on `test/Xpleria.LightFrame.Tests` returns `true` today — despite the name not ending `.UnitTest`. | 8.3 item 5 and Phase 0 item 5 now state it plainly: the props condition is **dead code**, not a defect, and renaming the project would be **cosmetic** — drop it from the Phase 0 work or delete the redundant condition. (The round-9/11 text that listed it as a hazard is corrected in place.) |
| **Verification-labelling convention** | Author rule | **"Verified" means checked by the author during this review** (a command was run, a file was read, or a doc source was cited) — it does **not** require the reviewer to be able to reproduce it. Where the evidence is not checked into the repo (a throwaway probe, generated build output), the claim is still **Verified** and says so explicitly, so a reviewer knows the evidence lives outside the repo rather than doubting the result. Applied to: the round-10 `LoadFrom` result (**verified**, probe not checked in) and the round-11 "solution builds clean on SDK 10.0.400" (**verified**, build output not checked in). Earlier wording that called these "author-reported / not independently reproduced" has been corrected. |

### Corrections found while implementing (not in the brief)

- **`Config/default/` is the *instance* folder, not a "defaults" layer.** `BaseApplication.ConfigFolderPath`
  = `ConfigFolderBasePath / ConfigFolderName / InstanceFolderName`; `ConfigFolderName` defaults to
  `"Config"`; `Constants.GetInstance` returns `"default"` when no `--instance` is passed. The App example
  passes `--instance=debug`, which is why its output lands in `Config/debug/`. Recorded in **3.3.0 step 6**.
- **Consequence: the sibling `Config/dev-config.json` and `Config/user-settings.json` are never read.**
  They sit in the config root beside the instance folder as dead duplicates.
- **The checked-in example stores cover nothing.** Every `examples/**/Config/*.json` is `{ "list": {} }`;
  the only non-empty store found is *generated output* under
  `examples/App/Xpleria.ExampleApp/bin/Debug/net8.0/Config/debug/dev-config.json`. The migrator fixture
  must be built from the real shape (now stated in 3.3.0, with the AQN-keyed JSON sample).
- **`ElementConfig` is a property, not a type.** The brief calls the four items "types"; only three are
  types. Noted in the 1.2.3 table so the classification is not applied to a non-existent type.