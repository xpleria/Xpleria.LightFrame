# Progress — Phase 5: Web stack (pipeline only)

> Status: **P5 implemented and gated.** Plan: `agent-docs/Phase-Plan.md` §Phase 5, spec
> `docs/upgrade/06-Web-Stack.md` (§6.2.0 the re-timed declarations, §6.2.A WebApplication,
> §6.2.B STJ protocol, §6.2.C static assets, §6.2.D settings via the new config system,
> §6.3 migration steps, §6.4 checklist). Items 1–2 of plan Phase 5 landed in P2 (hosting spine,
> web-server ownership); P5 is the body swap behind the P2 signature.

## What lands

| Contract | Where |
|---|---|
| `WebModule`2.ConfigureAppInternal(WebApplication)` — the classic `UseRouting`/`UseEndpoints` block retired; endpoint mapping at the top level (MapControllers + tagged mappings + SPA `MapGet`/`MapFallback`); the consumer `Configure(IApplicationBuilder)` override survives unchanged (`WebApplication` implements it) | `Web/WebModule`2.cs` |
| Owner gating: `WebOwnerMetadata` (endpoint metadata), `WebOwnerRegistry` (owner → base href + live `IPlugin.IsEnabled` probe), `WebOwnerGateMiddleware` (after `UseRouting`, 404 for a disabled owner's endpoints by metadata and for its base-href paths — covering static mounts and conventional MVC routes, which carry no metadata). Mappings are static; **availability is dynamic** — disable/enable never remaps. Open SignalR connections persist until reconnect (soft disable, stated deliberately) | `Web/Hosting/` |
| Deterministic load order: the scanner sorts dll enumeration and module/plugin folder enumeration by name (ordinal, case-insensitive) — web-path conflict resolution is by load order and must not vary per machine | `DependencyInjection/DefaultConfiguration.cs`, `WebModule`2` (plugin pipeline order) |
| SignalR on `System.Text.Json` (the protocol default): `AddNewtonsoftJsonProtocol` + the `Protocols.NewtonsoftJson` package reference removed; `AddJsonProtocol` pins the old wire contract (camelCase, named enums, ignore-null; STJ ISO-8601 date-times — Newtonsoft's `DateTimeZoneHandling.Utc` has no direct equivalent) | `Web/DependencyInjection/DefaultWebConfiguration.cs` |
| `ISignalRMapping.Map`/`IMvcRouteMapping.Map(IEndpointRouteBuilder)` return `IEndpointConventionBuilder?` (owner tagging). Source-compatible with the old `void` signature: statement calls compile unchanged | `Web.Abstractions/SignalR`, `Web.Abstractions/Mvc`, `Web/SignalR/SignalRMapping`1`, `Web/Mvc/MvcRouteMapping` |
| Self-host/cloud hand out a **built `WebApplication`** to the modules' `ConfigureApp`: `ISelfHostApplication.ConfigureApp(WebApplication)` (re-typed), `SelfHost.RunAsync`/`CloudHost.RunAsync` build via `WebApplication.CreateBuilder(WebApplicationOptions)` (environment through `WebApplicationOptions` — `builder.Host.UseEnvironment` throws on the minimal host), `UseUrls`/`UseKestrel` preserved, still fire-and-forget `RunAsync(ct)` with the `IHost` returned (`WebApplication` implements both `IHost` and `IDisposable`, so callers' hold/stop/dispose semantics are unchanged) | `SelfHost/Hosting/SelfHost.cs`, `SelfHost/SelfHostApplication.cs`, `SelfHost/SelfHostModule`2`, `SelfHost/GenericSelfHostService`2`, `Cloud/CloudModule`2`, `Cloud/Hosting/CloudHost.cs` |
| `SettingsHub` routes writes through the Level 3 write path when the new configuration system is composed: optional `ConfigLifecycleManager?` + `IEnumerable<IComponentConfig>?` (DI-injected when registered), the key matched by settings-type full name (ordinal-ignore-case), `UpdateSection` (merge semantics, validated, atomic, per-path lock — made public for this); the legacy store path stays for store-based consumers | `Web/SignalR/Hubs/SettingsHub.cs`, `Configuration/ConfigLifecycleManager.cs` |

## Gate (verified)

| Check | Result |
|---|---|
| `dotnet build -c Release -t:Rebuild` (whole solution incl. examples) | **0 errors; 26 warnings/TFM** (S2139 16, S1133 6, S4036 4 — unchanged from the P4 review round; the web stack adds zero findings) |
| `dotnet test -c Release` (net8 + net10) | **163/163** (155 prior + 8 new: owner-gate 404/sibling/restore, SPA fallback, STJ wire contract, scan determinism — per TFM) |
| Example-app smoke run (net8) | The spine starts AND the module's self-host web server starts; **0 failures** |
| Live serve check (curl, during the smoke run) | `/` → **200** (embedded SPA index fallback); `/framework/log-hub` → **400** (the hub endpoint is mapped and rejects a non-SignalR request — reachable) |

## Deferred / limitations (recorded, not assumed)

- *(Update 2026-12-04: this was wrong. The repo does contain a TypeScript client,
  `src/xpleria-light-frame`. Under owner decision D5 it is now kept, built and tested against the
  STJ contract. The original note follows.)*
- **TS client compatibility**: no TypeScript client exists in this repo, so the STJ wire-contract
  check is pinned by the serialized-options test (`ConfigureWebServices_SignalRJsonContract_
  MatchesTheNewtonsoftShape`) and the payload-level assertion; a coordinated TS client update
  remains the consumer's deliverable (Level 10).
- *(Update 2026-12-04: resolved. `GetSchemaList` merges the user-editable component-config schemas.
  `SettingsChangeBroadcaster` broadcasts `SettingsChanged`. `SettingsUpdated` sends a values snapshot
  for both config systems (`SettingsSnapshot`). The original notes follow.)*
- **`SettingsHub.GetSchemaList()`** still serves the legacy store's schema list: the new-system
  schema shape is a wire contract with no defined format and no consumer — deferred until the TS
  client work defines it.
- **`SettingsUpdated` re-broadcast on `IOptionsMonitor` change** is not wired: a generic bridge
  from a closed-generic monitor to the hub context needs a compose-time hook that exists only
  post-`Build()`; the file watcher + `IOptionsMonitor` already push the new values to options
  consumers.
- **`MapStaticAssets`**: not added — the examples ship no build-time `wwwroot` assets; the
  embedded/`WebRoot` plumbing stays (6.2.C).
- The round-2 review items already landed earlier (net8 CI leg, migrator rename safety, instance
  isolation/validation) are unchanged; server-ordering/shutdown tests stay deferred to the point
  where a real server hosted service is exercised — the smoke run + live serve check cover the
  pipeline gate empirically for now.

## Modernization point 2 follow-up — A-003 disabled-owner path boundary (2026-10-27)

The initial audit showed that disabled-owner gating treated `/alpha` as a prefix for `/alphabet/asset.js`, returning 404 for an unrelated route. `WebOwnerRegistry.IsPathDisabled` now matches the exact base path or a slash-delimited descendant, trims trailing slashes consistently, retains case-insensitive comparison, and preserves root-owner behavior. The new registry boundary test covers exact `/alpha`, descendants, `/alphabet`, trailing-slash base href, and `/` root; the TestServer owner-gate regression proves `/alphabet/asset.js` remains available while `/alpha` is disabled. Both tests failed against the prior implementation and passed on net8.0/net10.0 after the fix. Release/Debug whole-solution rebuilds passed with 0 errors and 8 existing S1133 warning instances; full MTP suites passed 283/283 each. Point-2 changes remained uncommitted/unstaged at that snapshot. The 2026-10-28 independent audit found no blockers; its non-blocking suggestion was an explicit case-variation assertion, not added because the implementation retains OrdinalIgnoreCase.

## Modernization point 3 follow-up — production web composition (2026-10-28)

The point-2 note above recorded the state before its commit; point 2 was subsequently committed locally as `982e473` and was not pushed. Point 3 closes A-004's production-composition coverage gap with `ProductionWebCompositionTests.ConfigureAppInternal_ComposesPluginAssetsRoutesFallbackAndSignalR`. It uses the real `WebModule.ConfigureAppInternal` pipeline and verifies an embedded plugin asset under a non-empty base href, MVC route, SPA fallback, owner gating across those paths and SignalR negotiate, the SignalR WebSocket JSON handshake, and enable restoration. It also asserts the `web.pipeline.configure` activity and configured counter. Bypassing the production owner gate and removing the counter increment each made the corresponding assertion fail; after restoration the focused test passed on net8.0/net10.0. This is TestServer composition coverage, not a live external-host/shutdown test. Full Release/Debug MTP suites passed 299 total per configuration, 0 failed/skipped.
