# Level 6 — Web Stack

## 6.1 Current state (verified)

`Xpleria.LightFrame.Web` builds on **ASP.NET Core with the classic `IApplicationBuilder` +
`UseRouting`/`UseEndpoints` model** (not minimal APIs). Real facts:

**`WebModule<TComponent, TPlugin>: BaseModule<TComponent, TPlugin>, IWebModule`** — the web
configuration surface. Its `ConfigureAppInternal(IApplicationBuilder app)` and
`ConfigureServicesInternal(IServiceCollection services)` run the ASP.NET pipeline:

- **Services:** `AddControllersWithViews().AddApplicationPart(WebRootAssembly)` +
  `AddRouting` + `ConfigureBaseServices` + `AddCors(policy)` +
  `DefaultWebConfiguration.ConfigureWebServices(...)`, then the module's `ConfigureServices`.
- **Pipeline (`ConfigureAppInternal`):** `UseCors(name)` (if a `CorsPolicy`) → `UseDefaultFiles`
  → `UseStaticFiles(EmbeddedFileProvider(...), RequestPath=GetBaseHref())` (embedded + optional
  physical `WebRoot` under `AppContext.BaseDirectory`) → **`UseRouting`** → **`UseEndpoints`**:
  `MapDefaultControllerRoute`; per-plugin SPA index `MapGet`; SignalR and MVC route mappings; the
  module's own SPA index `MapGet` + `MapFallback`; finally the module's overridable
  `Configure(IApplicationBuilder app)`.
- **Overrides:** `ConfigureAppInternal` is `protected`, so `SelfHostModule`/`CloudModule` call it
  through their own `ConfigureApp(...)` after `webHostStartedTcs.TrySetResult()`.

**Settings & mapping types** (`Xpleria.LightFrame.Web.Settings`, `.Web.Cors`, `.Web.Mvc`, `.Web.SignalR`):

- `WebSettings : IWebSettings` — `ConfigureSpaIndex`, `CorsPolicy`, `WebPath`, `WebRootAssembly`,
  `WebRootNamespace`; methods `AddMvcRouteMapping(routeName, controller, action, routePattern)`,
  `AddSignalRMapping<THub>(relativePath [, options])`, `GetBaseHref()`.
- `PluginWebSettings : WebSettings, IPluginWebSettings` — adds `ModuleWebPath`; base href becomes
  `/module-web-path/plugins/plugin-web-path`.
- `CorsPolicy(name, Action<CorsPolicyBuilder>)`, `MvcRouteMapping(...)`, `SignalRMapping<THub>(path [, options])`.

**SignalR — hubs** (`Xpleria.LightFrame.Web.SignalR.Hubs`):

- `LogHub(ILogger<LogHub>)` — `Log*` methods for browser-frontend logging.
- `NotificationHub` — push target for `WebApplication.SendNotificationAsync` (`Clients.All`.
  `SendAsync("Notify", ...)`).
- `SettingsHub(IApplicationContext, ILogger<SettingsHub>)` — on connect sends `SettingsUpdated`
  with `UserSettingsStore`; `GetSchemaList()`; `UpdateSettings(fqName, settingsString)` → calls
  `store.List[key].UpdateConfig(settingsString)`.

**Hub wiring** — `EndpointExtensions.AddFrameworkHubs(this IEndpointRouteBuilder, string baseHref = "")`
maps `framework/log-hub`, `framework/notification-hub`, `framework/settings-hub`.

**SignalR protocol** — `DefaultWebConfiguration.ConfigureWebServices`: `AddSignalR(o =>
o.EnableDetailedErrors = enableDebugging).AddNewtonsoftJsonProtocol(opt => opt.PayloadSerializerSettings
{ ... StringEnumConverter, NullValueHandling.Ignore, DateTimeZoneHandling.Utc })`. The Web csproj
references `Microsoft.AspNetCore.SignalR.Protocols.NewtonsoftJson`.

**SelfHost & Cloud** are built on this same `WebModule` (Level 5): `SelfHostModule`/`CloudModule`
run their own web host via `ConfigureAppInternal` + `ConfigureApp`.

### Honest assessment

- ✅ Solid feature surface (embedded static files, SPA fallback, CORS, SignalR hubs, MVC+mapping
  abstractions, self-host + cloud + browser-launch).
- ⚠️ **Classic pipeline, not minimal APIs.** `IApplicationBuilder`/`UseEndpoints` is supported
  (net8+ still compiles it) but is the legacy style; `WebApplication` is the modern host.
- ⚠️ **SignalR uses `NewtonsoftJson` protocol** and pulls `SignalR.Protocols.NewtonsoftJson` — a
  legacy serialization dependency in the web stack.
- ℹ️ Static files are served via `UseStaticFiles(EmbeddedFileProvider)`, so they get no build-time
  fingerprinting/compression. This is **not** fixable by switching to `MapStaticAssets` — that serves
  build-time-discovered assets only (see 6.2.C).
- ⚠️ `SettingsHub.UpdateConfig` relies on the legacy store config events (`Task.Run` fan-out).

---

## 6.2 Target state (modernized)

### 6.2.0 The declaration mechanism (corrected: **before the pipeline is built**, not before `Build()`)

Level 1.2.1 originally said web mappings must be **known** during compose — before `Build()`. That was
**wrong**, and it is worth being precise about why, because the fix is simpler than the claim:

> **You cannot instantiate modules before `Build()`.** `BaseModule`'s constructors take
> `(string moduleName, IServiceProvider applicationServiceProvider, ILogger<…> logger)`, and
> `LoadAllPlugins()` resolves the plugin set with
> `ApplicationContext.ServiceProvider.GetServices<IPlugin>()`. Neither the provider nor the logger
> exists before the container is built. Building an interim provider to get them is exactly the
> anti-pattern 3.2.4 bans, and changing those constructors breaks every module subclass in the wild.
> So "the module instance is already constructed at load time" only holds **after** `Build()`.

The verified call order that must be re-arranged (`BaseModule<TComponent,TPlugin>.InitAsync`):

```text
OnBeforeInitAsync → ConfigureModule() → LoadAllPlugins() → LoadAllComponents()
                  → OnStartHostAsync()  (starts the web host)  → SetServiceProviders
                  → OnInitAsync → InitComponentsAsync → InitPluginsAsync
```

Also verified: `WebModule.ConfigureModule()` calls `ConfigureSettings(this.WebSettings)` (the hook
consumers override for CORS / web path / mappings); `SelfHostModule.ConfigureModule()` adds
`ConfigureSelfHostSettings(...)`; `IsPluginConflicted` runs during `LoadAllPlugins()`;
`ConfigureAppInternal(app)` iterates `LoadedPluginsList.OfType<IWebPlugin>()` and reads each
`plugin.WebSettings`.

**Only some declarations actually need to precede `Build()`** — the *service-side* ones. The
*pipeline-side* ones are consumed only when the pipeline is built, which is after `Build()`, when the
container exists. Split accordingly:

> **Decision: keep the constructors and the resolution intact. Register service-side pieces
> pre-`Build()` with *deferred* options; run the existing "load" (load plugins, `ConfigureSettings`,
> `ConfigurePlugin`, conflict resolution) right after `Build()` and before `ConfigureAppInternal(app)`.**
> The governing rule becomes **"known before the pipeline is built"** — not "before `Build()`".

| What | Where | How |
|------|-------|-----|
| Service-side declarations — CORS policies, MVC application parts, SignalR options, `AddControllersWithViews()`, `AddCors()`, `AddSignalR()` | **pre-`Build()`**, in compose | Register the services with **deferred** option configuration that reads the modules once the container exists: `services.AddOptions<CorsOptions>().Configure<WebDeclarationSource>(…)`, `PostConfigure<MvcOptions>`, and the runtime `ApplicationPartManager` for parts. Nothing here needs a module *instance* at registration time. |
| Pipeline-side declarations — `WebSettings` web path/base href, MVC + SignalR mappings, static roots, SPA index | **after `Build()`, before the pipeline** | Resolve modules/plugins from the container, run `ConfigureSettings`/`ConfigurePlugin`, resolve conflicts, then apply in `ConfigureAppInternal`. |

This is the idiomatic .NET shape (options + `ApplicationPartManager` + `UseStaticFiles`), not a new
framework concept, and it means **no constructor change and no interim provider**.

Consequences to state explicitly:

- **`ConfigureSettings` can read `IConfiguration` *and* `IOptions`** — because it now runs after
  `Build()`. The earlier "compose can only see `IConfiguration`" caveat disappears. It must not
  *resolve services into long-lived fields* beyond what the container already gives it, but it may
  read bound options.
- **Do not change `ConfigureSettings`'s timing twice.** Consumers who currently do work in
  `ConfigureSettings` that depends on an initialized container (e.g. reading a component's state)
  still break, because the load moment now precedes `OnInitAsync`. That is a **consumer-facing
  migration note** for Phase 5, not an internal detail.
- The alternative — a static `IWebDeclaration` hook — remains **not** recommended: it is a breaking
  change for every `ConfigureSettings` override and buys nothing this reordering does not.

#### Plugin web-path conflicts

`IsPluginConflicted` already runs at load and already excludes losers (`ConflictedPluginsList`). With
mappings applied statically, that resolution must be **complete and deterministic before any endpoint
is mapped**:

- **Load order is the tiebreak** — first loaded wins, later conflicts are excluded and logged at
  `Error`. But directory enumeration order (`Directory.GetFiles`/`GetDirectories`) is **not
  guaranteed**, so load order must be made deterministic first (sort by module/plugin type name, then
  path) — otherwise the same plugin set produces a different pipeline on a different machine.
- Excluded plugins must be **visible**: surfaced on the application context and in health/status
  (Level 7), not just logged, so an operator can see *why* a route is missing.
- Offer a policy (recommended default: **fail fast on conflict**, since two plugins claiming one path
  is almost always a packaging error) with "first wins + warn" as the escape hatch for intentional
  overlays.

#### Runtime `DisableAsync` vs statically mapped endpoints

A built `WebApplication` cannot be re-mapped, so:

> **Mappings are static; *availability* is dynamic. `DisableAsync` never unmaps.**

**Do not use endpoint filters as the gate.** `IEndpointFilter` applies to minimal-API handlers only;
MVC needs action filters, hubs need `IHubFilter`, and embedded/static files are middleware rather than
endpoints — three mechanisms for one rule, and it would miss static assets entirely. Instead:

1. **Tag** every mapped endpoint with its owner (an `EndpointMetadata` entry carrying the owning
   module/plugin id) when the mapping is applied.
2. **Add one gating middleware** immediately after `UseRouting` that inspects the matched endpoint's
   owner metadata and returns **404** when that owner is disabled. One rule, uniform across MVC
   controllers, hubs, minimal endpoints, and mapped static assets.
3. **Say what happens to already-open SignalR connections.** Gating the negotiate/route handshake
   stops *new* connections; existing ones stay connected because the transport is already
   established. Decide explicitly: either (a) keep a per-owner connection registry and abort active
   connections on `DisableAsync` (`HubCallerContext.Abort()`), or (b) document that open connections
   persist until the client reconnects, in which case the gate applies on reconnect. Recommended:
   (a) for a hard disable, (b) if disable is meant to be soft. Either way it is **stated**, not
   discovered.

Then `DisableAsync` flips state and routes stop answering (no pipeline rebuild); `EnableAsync` flips
it back, with services still registered — so disabling must not dispose the provider out from under
the endpoints. Rebuilding the host to remap is rejected: it drops in-flight requests and makes
enable/disable a restart by another name.

State this in Level 1 next to `IPlugin.DisableAsync` so nobody reads "disabled" as "unmapped", and
cover it in Level 8.

#### Make the load-moment breaks loud, don't rely on the changelog

In the load moment, components and plugins are **loaded but not initialized** — reading their state
returns defaults **silently**. A changelog note is not enough; add guards. But be careful, because the
obvious guard breaks the design:

> ⚠️ **Do not make `GetLoadedComponents()`/`GetLoadedPlugins()` throw in the loaded state.**
> `ConfigureAppInternal` runs in the **pipeline** moment, which is *after* load and *before*
> `InitAsync` — it legitimately enumerates `LoadedPluginsList` and reads `plugin.WebSettings`. A throw
> there would break the pipeline the mechanism exists to build. Scope any accessor throw to
> **before/during load only**.

Two guards that are both safe and effective:

1. **Guard the declaration source.** Whatever object the deferred options read
   (`AddOptions<CorsOptions>().Configure<WebDeclarationSource>(…)` **and** the equivalent
   `IConfigureOptions<KestrelServerOptions>` source — see 5.2.1) must **throw if read before
   load completes**. Otherwise an early `IOptions<CorsOptions>`/`KestrelServerOptions` resolution
   caches empty settings for the whole process — the worst kind of failure, because it looks like
   configuration that simply did not apply.
2. **Guard the *elements*, not the collections — and be honest about how far that reaches.** Add
   explicit `IsLoaded`/`IsInitialized` and make the state-dependent members **the base classes define**
   throw when used too early (e.g. `Config`, the service provider — following the pattern the code
   already uses: `"Cannot init module before setting service provider. Service provider is null."`).

   > **This guard is only partial, and must not be oversold.** A base class can only guard members it
   > declares. The state a consumer's `ConfigureSettings` typically reads lives on their **own**
   > `TComponent`/`TPlugin` subclass — `MyComponent.CurrentThing` — and **no base guard can see it**.
   > That case still fails silently, which is why the **changelog entry (Level 10) stays** alongside
   > the guard rather than being replaced by it. Guard what the framework owns; document the rest.

Cover all of it with tests (Level 8), including a concrete example of the failure the guard **cannot**
catch, so the limitation is recorded as fact rather than assumed:

- the declaration source read too early → throws;
- a base-declared member (service provider/`Config`) read before init → throws;
- **a consumer subclass member read in `ConfigureSettings` → still returns its default** (documented
  limitation, asserted so nobody believes it is covered).

### A. Migrate to `WebApplication` (minimal APIs)

`WebModule` should configure a `WebApplication` created by `builder.Build()` rather than bolt
onto `IApplicationBuilder`:

```csharp
// example target shape
var app = builder.Build();                 // WebApplication
app.UseCors(...);
app.UseDefaultFiles();
app.UseStaticFiles();                       // embedded WebRoot assets (6.2.C — MapStaticAssets can't serve these)
// app.MapStaticAssets();                   // additive, only for the host app's own build-time assets
app.MapControllers();
app.MapHub<LogHub>("/framework/log-hub");
app.MapHub<NotificationHub>("/framework/notification-hub");
app.MapHub<SettingsHub>("/framework/settings-hub");
app.MapFallbackToFile("index.html");
app.Run();
```

Keep the module's `ConfigureAppInternal` as the single composition point, but re-type it to take
a `WebApplication`. `SignalRMapping<THub>.Map(IEndpointRouteBuilder)` and
`MvcRouteMapping.Map(IEndpointRouteBuilder)` already target `IEndpointRouteBuilder`, so they
carry over unchanged — only the `IApplicationBuilder`-taking overloads are retired.

> **This is the *pipeline* moment, not compose and not `InitAsync` (Level 1.2.1).** `ConfigureAppInternal`
> runs on the `WebApplication` returned by `builder.Build()`, consuming declarations produced in the
> **load** moment immediately before it (moment 2) — which is itself after `Build()`, because the
> module instances come from the container (Level 6.2.0). It cannot come from async module init. This also
> fixes the web-server ownership model to **(1) host owns the server** (Level 5.2.1): the modules
> declare, `GenericWebHostService` serves, and `InitAsync` must not wait for the server.

### B. SignalR → `System.Text.Json` protocol

Swap `AddNewtonsoftJsonProtocol` for the default `System.Text.Json` protocol (it's the SignalR
default when you call `.AddSignalR()` — just **drop** the `.AddNewtonsoftJsonProtocol` call and
the `SignalR.Protocols.NewtonsoftJson` reference). Configure the JSON hub options explicitly to
keep the existing contract (named enums, ignore-null, UTC):

```csharp
services.AddSignalR(o => o.EnableDetailedErrors = enableDebugging)
    .AddJsonProtocol(o =>
    {
        o.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        o.PayloadSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        // STJ writes DateTime as ISO-8601 UTC; on read, normalize Kind to Utc explicitly
        // (Newtonsoft's DateTimeZoneHandling.Utc has no direct STJ equivalent).
    });
```

> The earlier draft's
> `AddJsonProtocol(o => o.PayloadSerializerOptions.Configure(new JsonHubProtocolOptions()))` was
> nonsensical (passing hub options into serializer options). Use the property assignments above.

> **Wire-format change → TypeScript client impact.** Newtonsoft and STJ differ in observable ways:
> STJ's default is case-insensitive property matching but **PascalCase** on the wire unless you set
> `CamelCase` (Newtonsoft here was configured camelCase + `StringEnumConverter` + ignore-null + UTC),
> and `Newtonsoft` allowed some constructs STJ rejects (e.g. non-string dictionary keys, trailing
> commas). Switching protocols can therefore break the matching TypeScript client (`LogHub`,
> `NotificationHub`, `SettingsHub` methods and the settings payload). Treat "TS client compatibility"
> as an explicit deliverable: diff the serialized payloads before/after, pin the options to reproduce
> the old contract exactly, and ship a coordinated TS client update (see Level 10).

Remove `Xpleria.LightFrame.NewtonsoftJson` from the Web package; keep it only as an opt-in compat
extension (Level 3).

### C. Static assets — keep `UseStaticFiles` for embedded assets; `MapStaticAssets` only for build assets

> **Correction.** An earlier draft claimed `MapStaticAssets` "works with the embedded/`WebRoot` assets
> LightFrame already ships." **That is wrong.** `MapStaticAssets` serves *static web assets*
> **discovered at build time** — the SDK's generated manifest, fingerprinted and compressed from the
> project's `wwwroot` / `StaticWebAsset` items. Content served through an `EmbeddedFileProvider`
> (embedded resources inside a module/plugin assembly) is **not in that manifest** and will not be
> served by it. Verified against the ASP.NET Core static-files docs: asset discovery is a build-time
> step, and extra locations are added with *additional* `UseStaticFiles` instances, not by
> `MapStaticAssets`.

> **Pending empirical confirmation.** The correction below rests on the framework documentation
> (asset discovery is a build-time step; extra locations come from additional `UseStaticFiles`
> calls). That is strong evidence but not a test. **Phase 5.0 task 0** is a throwaway-app check —
> an `EmbeddedFileProvider` mount plus `MapStaticAssets()` — before this decision is treated as
> settled.

So the two mechanisms are not interchangeable here, and the plan must stop treating them as such:

- **Keep `UseStaticFiles(new StaticFileOptions { FileProvider = new EmbeddedFileProvider(...), RequestPath = GetBaseHref() })`** for the module/plugin `WebRoot` assets — that is the only thing that can serve them. Same for the physical `AppContext.BaseDirectory/WebRoot` mount.
- **Add `MapStaticAssets()`** only if the *host app* ships build-time assets of its own (a real `wwwroot` with a bundler/fingerprinting pipeline). It is additive, not a replacement, and it does not remove the embedded-file plumbing.
- Keep `ConfigureSpaIndex`/SPA-fallback semantics via `MapFallbackToFile` / the existing
  `ReturnIndexFile` path — those read from the embedded provider, so they are unaffected by the
  choice above.
- The claimed benefit ("removes a chunk of hand-rolled static-file plumbing") is therefore **retracted**:
  the plumbing stays. The upside of `MapStaticAssets` is limited to whichever assets are genuinely
  build-time artifacts, and LightFrame's module assets are not.

Layer order still matters: the embedded mounts and the physical `WebRoot` mount must be registered in
the same relative order as today (module → plugins → physical), and the gating middleware (6.2.0)
must sit **after** `UseRouting` and before the static mounts if disabled-owner assets are to 404.

### D. Settings via the new config system (Level 3)

`SettingsHub`/`WebApplication` should read settings through `IOptionsMonitor<TSettings>` from the
`Configuration` package, and push `SettingsUpdated` on monitor change instead of the legacy store
`Task.Run` fan-out. `UpdateSettings` must go through the new **write path** (Level 3.2.7) — merge
(no `PopulateObject`) → atomic file write → file watcher → `IOptionsMonitor` → re-broadcast — and
`GetSchemaList()` must serve schemas from the new `IComponentConfig` metadata, not the legacy
embedded-resource lookup.

> **This is a TypeScript client contract.** `SettingsHub` is called by the frontend, so the method
> name, its `(fullyQualifiedName, settingsString)` signature, the partial-update semantics, and the
> `SettingsUpdated`/schema payloads are all wire contracts. Decide and document whether they stay
> byte-compatible; if `UpdateSettings` moves from `PopulateObject`-merge to full-replace, the TS
> client must send complete objects. Add a "TS client compatibility" check to the Level 6 gate.

---

## 6.3 Migration steps

1. Switch `WebModule`/`SelfHostModule`/`CloudModule` composition from `IApplicationBuilder` to
   a `WebApplication` passed to `ConfigureAppInternal`, and implement 6.2.0: service-side pieces
   registered pre-`Build()` with deferred options; "load" (`ConfigureSettings`/`ConfigurePlugin`/
   conflict resolution) moved to immediately **after** `Build()` and before `ConfigureAppInternal`.
2. Remove `.AddNewtonsoftJsonProtocol()` + `SignalR.Protocols.NewtonsoftJson`; let SignalR use its
   `System.Text.Json` default; re-add explicit JSON options (see 6.2.B) to preserve the wire
   contract, and verify against the TypeScript client.
3. **Keep `UseStaticFiles` + `EmbeddedFileProvider`** for module/plugin `WebRoot` assets (6.2.C —
   `MapStaticAssets` serves build-time-discovered assets only and cannot see embedded resources).
   Add `MapStaticAssets()` only for the host app's own build-time assets, if it has any.
4. `SettingsHub`/`WebApplication` adapt to `IOptionsMonitor<TSettings>` and the Level 3.2.7 write
   path (merge → atomic write → monitor → push); `GetSchemaList()` reads from `IComponentConfig`.
5. Keep `AddFrameworkHubs` + `SignalRMapping<THub>` (unchanged — they target `IEndpointRouteBuilder`).

---

## 6.4 Verification checklist

- [ ] WebModule builds against `Microsoft.Extensions.Hosting`; no `IApplicationBuilder`-only path.
- [ ] No `NewtonsoftJson` SignalR protocol / package reference in the Web stack.
- [ ] `AddJsonProtocol` options reproduce the old payload contract (camelCase, named enums,
      ignore-null, UTC) — verified by diffing serialized payloads.
- [ ] **TS client compatibility** verified: hub method names/signatures and the settings
      payload/schema shapes still match the matching TypeScript client.
- [ ] `SettingsHub.UpdateSettings` uses the documented merge semantics and the Level 3 write path.
- [ ] Declarations produced in the **load** moment (after `Build()`, before the pipeline):
      `ConfigureSettings`/`ConfigurePlugin` run then, and the pipeline consumes only those declarations
      (6.2.0) — no constructor change, no interim provider.
- [ ] Service-side web pieces are registered pre-`Build()` with **deferred** options and read the
      modules once the container exists.
- [ ] Load order is deterministic; web-path conflicts resolved **before** mapping (fail-fast default,
      or first-wins + warn); excluded plugins are visible in health/status.
- [ ] `DisableAsync` gates the owner's endpoints to **404** without remapping; `EnableAsync` restores
      them; a sibling's routes are unaffected.
- [ ] Which container serves controllers/hubs is settled (2.2.D); a host-scope-resolvable dependency
      is the documented way to feed a controller/hub.
- [ ] Load moment is an explicit step (`ILoadableElement.LoadAsync`, idempotent; `InitAsync` self-loads)
      — model (2) unchanged, model (1) loads before the pipeline (1.2.2).
- [ ] Load-moment guards in place: the declaration source (CORS **and** Kestrel options) throws if read
      before load completes; base-declared element members throw when used before init — and
      `GetLoadedPlugins()` still works in the loaded state, because the pipeline needs it (6.2.0).
- [ ] The guard's limit is **documented, not glossed**: a consumer subclass member read in
      `ConfigureSettings` still returns its default; the changelog entry stays alongside the guard.
- [ ] Hubs (`framework/log-hub`, `framework/notification-hub`, `framework/settings-hub`) reachable.
- [ ] SPA index fallback works; module/plugin `WebRoot` assets still resolve through
      `UseStaticFiles` + `EmbeddedFileProvider` (6.2.C — `MapStaticAssets` cannot serve them).
- [ ] Existing `MvcRouteMapping`/`SignalRMapping` consumer code still compiles.