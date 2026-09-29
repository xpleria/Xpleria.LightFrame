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
   optional capability (NLog, Serilog, observability, YAML) lives in extension packages.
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
`IConfigRoot`/`IOptions` layer per Level 3), `Xpleria.LightFrame.Configuration.Yaml`
(`YamlDotNet`), `Xpleria.LightFrame.Logging.Serilog` (Serilog provider),
`Xpleria.LightFrame.Observability` (OpenTelemetry + health checks),
`Xpleria.LightFrame.NewtonsoftJson` (compat serialization only).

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
| YAML | `YamlDotNet` | `18.1.0` |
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
feed: `System.CommandLine 2.0.12`, `Scrutor 7.0.0`, `YamlDotNet 18.1.0`, `xunit.v3 4.0.1`,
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
| `Semaphore` isn't portable (Unix); `createdNew` ignored; lock in `AppContext.BaseDirectory` blocks distinct instances and can be read-only | **5.2** rewritten — a **per-instance file lock** in a writable machine-scoped dir; `createdNew` shown for the Windows-only mutex path; `Semaphore` dropped. |
| Bigger issue: `StartAsync => InitAsync` can deadlock if a module's init needs the server | Explicit deadlock note + a required test (Level 5.2, 5.4, 8.2, Phase 1 gate). |
| Phase 1 / Level 8 still said "mutex", "named `Mutex`", "`BackgroundService` adapter" | Updated to per-instance file lock and `IHostedService` (Level 10 Phase 1; Level 8 hosting bullet). |
| `PathAssemblyResolver` alone throws (needs the core assembly); MLC now buys little | **2.2.A** — **`MetadataLoadContext` dropped**; use one real load with `ReflectionTypeLoadException`/`e.Types.Where(t => t != null)` and log skips. Removed from Phase 2 and the package baseline. |
| `ModuleLoadContext` defers *all* `System.*`/`Microsoft.Extensions.*` to default — a plugin's own package/version fails | **2.2.C** — a tight `_shared` contract allow-list, then **default-context-first with a plugin-folder fallback**. |
| TFM table didn't explain net8-kept vs net9-dropped | **0.2** — consumer reach (net8 is the LTS consumers are on), plus a caveat that net8 EOL lands before Phases 0–6 finish, so it is a temporary compat TFM. |
| `IModule<TComponent>` sketch dropped its `: IModule` base; `IList`→`IReadOnlyList` unremarked | **1.2** — generic interface now derives `: IModule` (noted as a change from today); the `IList`→`IReadOnlyList` break is called out for the changelog. |
| Hub needs a whitelist of UI-editable components | **3.2.7** item 4 + `IComponentConfig.UserEditable` (default false). |
| `JsonNode` merge needs array/null semantics | **3.2.7** item 1 — arrays replace wholesale (matches Newtonsoft), `null` is a no-op (matches the legacy `NullValueHandling.Ignore`), type mismatch rejects the whole update. |
| Journal still claimed the `Constants` refactor is done | **Already fixed in round 1** — `docs/internal/journal.md` now marks it `[ ]` "not done yet" (the reviewer's copy predated that edit). |