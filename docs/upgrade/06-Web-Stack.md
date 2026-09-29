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
- ⚠️ Static files served via `UseStaticFiles(EmbeddedFileProvider)` are not the optimized
  `MapStaticAssets`; no fingerprinting/compression pipeline.
- ⚠️ `SettingsHub.UpdateConfig` relies on the legacy store config events (`Task.Run` fan-out).

---

## 6.2 Target state (modernized)

### A. Migrate to `WebApplication` (minimal APIs)

`WebModule` should configure a `WebApplication` created by `builder.Build()` rather than bolt
onto `IApplicationBuilder`:

```csharp
// example target shape
var app = builder.Build();                 // WebApplication
app.UseCors(...);
app.UseDefaultFiles();
app.UseStaticFiles();                       // or app.MapStaticAssets() for optimized delivery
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

### C. Static assets — `MapStaticAssets` (ASP.NET Core 9+ / 10)

For the SPA index + web root, prefer the optimized **`MapStaticAssets()`** (fingerprinted,
compressed, conditional requests, generated by the build) over `UseStaticFiles(EmbeddedFileProvider)`.
It works with the embedded/`WebRoot` assets LightFrame already ships and removes a chunk of
hand-rolled static-file plumbing. Keep `ConfigureSpaIndex`/SPA-fallback semantics via
`MapFallbackToFile`.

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
   a `WebApplication` passed to `ConfigureAppInternal`.
2. Remove `.AddNewtonsoftJsonProtocol()` + `SignalR.Protocols.NewtonsoftJson`; let SignalR use its
   `System.Text.Json` default; re-add explicit JSON options (see 6.2.B) to preserve the wire
   contract, and verify against the TypeScript client.
3. Replace `UseStaticFiles` with `MapStaticAssets` (verify `index.html` fallback and `WebRoot`
   assets still resolve).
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
- [ ] Hubs (`framework/log-hub`, `framework/notification-hub`, `framework/settings-hub`) reachable.
- [ ] SPA index fallback works; `MapStaticAssets` serves the `WebRoot`/embedded assets.
- [ ] Existing `MvcRouteMapping`/`SignalRMapping` consumer code still compiles.