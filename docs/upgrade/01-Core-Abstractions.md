# Level 1 — Core Abstractions

## 1.1 Current state (verified)

All core contracts live in `src/Xpleria.LightFrame.Abstractions/`. Real namespaces:

| Interface | Namespace | Purpose |
|-----------|-----------|---------|
| `IApplication` | `Xpleria.LightFrame` | Waits until initialization completes. |
| `IApplicationContext` | `Xpleria.LightFrame` | DI access + config stores, events, environment, instance. |
| `IComponent` | `Xpleria.LightFrame` | Module feature component (`IFirstClassElement`). |
| `IElement` | `Xpleria.LightFrame` | Common element structure (name, type, config, icon, async init). |
| `IFirstClassElement` | `Xpleria.LightFrame` | `IElement` + orderly async shutdown. |
| `IModule` | `Xpleria.LightFrame` | Module: exposes Mono.Options command-line options. |
| `IModule<TComponent>` | `Xpleria.LightFrame` | Module exposing loaded feature components. |
| `IModule<TComponent,TPlugin>` | `Xpleria.LightFrame` | Module exposing components + plugins, plugin disable. |
| `IPlugin` | `Xpleria.LightFrame` | Module plugin: enable/disable, DI config, provider injection. |
| `IApplicationStartupConfig` | `Xpleria.LightFrame.Service` | Startup config (ct, env, service info). |
| `IService` | `Xpleria.LightFrame.Service` | Service lifecycle (started/stopped, Start/Stop/Wait). |
| `IService<TApplication>` | `Xpleria.LightFrame.Service` | `IService` typed to an application; exposes `Application`. |
| `IServiceInfo` | `Xpleria.LightFrame.Service` | Service name / display name / description. |
| `IConfigStore` | `Xpleria.LightFrame.Config` | Common config store. |
| `IElementConfig` | `Xpleria.LightFrame.Config` | Dev config + user settings pair. |
| `IJsonConfig` | `Xpleria.LightFrame.Config` | Config object (schema, reset, serialize, update, event). |

**Element contract** — `IElement` (`IElement.cs`):

```csharp
ComponentType ComponentType { get; }
IElementConfig ElementConfig { get; }
string? Icon { get; }
string Name { get; }
Task InitAsync(CancellationToken cancellationToken = default);
```

`IFirstClassElement : IElement` adds `Task ShutdownAsync(CancellationToken = default)`. `IApplication :
IFirstClassElement` adds `Task WaitForInitializationAsync(CancellationToken = default)`.

**Component/plugin contracts** — sync-only DI hooks by design (the doc comments note these are
in-memory descriptor bookkeeping, "never I/O"):

```csharp
// IComponent : IFirstClassElement
void ConfigureServices(IServiceCollection services);
void SetServiceProvider(IServiceProvider serviceProvider);

// IPlugin : IElement
bool IsEnabled { get; }
bool CanDisable(); bool CanEnable();
void ConfigureServices(IServiceCollection services);
Task<bool> DisableAsync(CancellationToken = default);
Task<bool> EnableAsync(CancellationToken = default);
void SetServiceProvider(IServiceProvider serviceProvider);
```

**Module contracts:**

```csharp
// IModule : IFirstClassElement
OptionSet CommandLineOptions { get; }                       // Mono.Options

// IModule<TComponent> where TComponent : IComponent
IList<TComponent> GetLoadedComponents();

// IModule<TComponent,TPlugin> : IModule<TComponent>
Task<bool> DisablePluginsAsync();
IList<TPlugin> GetLoadedPlugins();
```

**Service contracts** (`Service/`): `IService` (`Started`/`Stopped` events;
`StartAsync(IServiceInfo, HostingEnvironmentType, Action<IServiceCollection>?, Action<IServiceProvider>?,
CancellationToken)`; `StopAsync`; `WaitForInitializationAsync`), `IService<TApplication>` (adds
`TApplication? Application`), `IServiceInfo` (`Name`/`DisplayName`/`Description`),
`IApplicationStartupConfig` (`CancellationToken`, `HostingEnvironment`, `ServiceInfo`).

**Element lifecycle (the real hooks — there are no `OnStart`/`OnStop`/`Run` names anywhere):**

- `BaseElement.InitAsync` → `OnBeforeInitAsync` → `OnInitAsync` → `CompleteInitialization`; guarded
  by `IsInitialized` (re-entrant call → `OnAlreadyInitialized`).
- `BaseFirstClassElement.ShutdownAsync` → `OnShutdownAsync`.
- `BaseModule<TComponent,TPlugin>.InitAsync` (sealed) pipeline:
  `OnBeforeInitAsync` → `ConfigureModule` → `LoadAllPlugins` → `LoadAllComponents` →
  `OnStartHostAsync` (composes module `ServiceProvider`) → `SetPluginServiceProviders` →
  `SetComponentServiceProviders` → `OnInitAsync` → `InitComponentsAsync` → `InitPluginsAsync` →
  `CompleteInitialization`.
- Shutdown (sealed): components first (via `BaseModule<TComponent>`), then plugins
  (`DisableAsync` each; failures → `FailedPluginsList`).

**Honest assessment of the current abstractions:**

- ✅ Async-first, DI-composed module lifecycle, typed `IModule<TComponent,TPlugin>`.
- ⚠️ `IModule` exposes `Mono.Options.OptionSet` — leaks a legacy CLI dependency into the contract.
- ⚠️ Custom config (`IJsonConfig`/`IConfigStore`) instead of `IConfiguration`/`IOptions`;
  see Level 3.
- ⚠️ Static `Constants` global state; see Level 3/5.
- ⚠️ Multi-type overloads (`IModule<TComponent>` vs `<TComponent,TPlugin>`) are functional but
  add surface; consider collapsing via a single generic where plugins are optional.

---

## 1.2 Target state (modernized contracts)

Keep the proven async-first shape; remove the legacy leaks.

**Drop `Mono.Options` from the contract.** Replace `OptionSet CommandLineOptions` with a
`System.CommandLine`-friendly or DI-provided options model, or remove the member entirely and let
modules read options through `IConfiguration` (arguments/provider bound via `IConfigurationBuilder`):

```csharp
public interface IModule : IFirstClassElement
{
    // Before:  OptionSet CommandLineOptions { get; }      // Mono.Options — REMOVED
    // No CLI dependency in the contract. Modules read args via IConfiguration if they need them.
}
```

**Bind config to the Options pattern.** Element config moves from the hand-rolled
`IJsonConfig`/`IConfigStore` to `Microsoft.Extensions.Configuration` + `IOptions<TSettings>`.
The abstractions package then depends only on `Microsoft.Extensions.*` abstractions
(`DependencyInjection.Abstractions`, `Logging.Abstractions`, `Options`, `Hosting.Abstractions`).

**Keep the service layer but host it on the generic host** (Level 5). `IService` can be replaced
by a thin `IHostedService` adapter so you keep the `IService<TApplication>` comfort model without
the custom coordinator.

### Goal contract sketch (revised)

> **Correction.** An earlier draft of this chapter collapsed everything onto a single `IModule`
> that mandated `LoadedComponents`/`LoadedPlugins` and folded `ShutdownAsync` into `IElement`.
> That contradicts both the README ("plugins are optional extensions, not a fundamental
> architectural layer"; an application may be "an application with a single module and no
> components at all") and today's contracts (`IPlugin : IElement`, not `IFirstClassElement`;
> plugins stop via `DisableAsync`, not `ShutdownAsync`). It also introduced an async
> `ConfigureModuleAsync`, which contradicts 1.1's sync-by-design DI hook. The revised target keeps
> components/plugins optional and the DI hooks sync:

```csharp
// IElement is the common shape. ShutdownAsync stays on IFirstClassElement — NOT on IElement.
public interface IElement { /* ComponentType, Name, Icon, InitAsync */ }
public interface IFirstClassElement : IElement { Task ShutdownAsync(CancellationToken ct = default); }

// IComponent : IFirstClassElement   → ConfigureServices + SetServiceProvider + ShutdownAsync
// IPlugin    : IElement             → Enable/DisableAsync + ConfigureServices + SetServiceProvider
//                                     (no ShutdownAsync — unchanged from today)

public interface IModule : IFirstClassElement
{
    // No CLI dependency in the contract. No mandatory component/plugin members either:
    // a module with no components and no plugins is valid (README).
}

// Typed access lives on OPTIONAL, module-defined extension interfaces — not on IModule.
// NOTE: the target gives the generic interface an `: IModule` base (today `IModule<TComponent>` does
// NOT derive from `IModule`; it is `BaseModule` that implements both). After `OptionSet` is removed
// from `IModule` it has no members, so adding the base is free for `BaseModule`-derived modules and
// makes "a generic module is also an IModule" true by construction.
public interface IModule<TComponent> : IModule where TComponent : IComponent
{
    IReadOnlyList<TComponent> GetLoadedComponents();   // empty when the module has none
}

public interface IModule<TComponent, TPlugin> : IModule<TComponent> where TPlugin : IPlugin
{
    IReadOnlyList<TPlugin> GetLoadedPlugins();
    Task<bool> DisablePluginsAsync();
}
```

> **Breaking change to call out:** the return types change from `IList<T>` to `IReadOnlyList<T>`.
> That is a source break for any consumer that assigned the result to `IList<T>` or mutated it (the
> current implementation already returns a **copy**, so mutation was never meaningful). At 0.1.x this
> is allowed — list it in the changelog rather than shimming it.

**Decision — keep the generic `IModule<TComponent,TPlugin>` hierarchy (recommended).** The
review flagged that the plan never decided this. It should, explicitly: keep it. The generic
interfaces already express *optional* components/plugins through separate extension interfaces
rather than mandatory members, which is exactly the property the README requires. Collapsing to a
single non-generic `IModule` is what created the README conflict; removing the generic hierarchy
is a separate, larger breaking change with no correctness benefit. Typed lookup
(`GetComponent<T>`/`GetPlugin<T>`) can be *added* on `IApplicationContext` without removing the
generics. If you do decide to collapse later, do it in its own phase with a migration note — not
as a side effect of removing `Mono.Options`.

**Do not add `ConfigureModuleAsync`.** DI registration is in-memory descriptor bookkeeping and is
sync by design (see the `IComponent`/`IPlugin` doc comments in 1.1). A module's asynchronous
start-up work already has a home: `InitAsync` → `OnBeforeInitAsync`/`OnInitAsync`.

---

## 1.3 Migration steps

1. Move `ComponentType`/`HostingEnvironmentType`/`NotificationType` enums unchanged into the
   abstractions package; they are fine as-is.
2. Delete `Mono.Options` references from `IModule` and `IOptionsProvider`.
3. Introduce `IApplicationContext` member additions for `IConfiguration Root` and typed
   `GetOptions<TSettings>()` (Level 3), implemented by `BaseApplication`.
4. Keep `ConfigureServices(IServiceCollection)` sync hook on `IComponent`/`IPlugin` (it is
   correct by design); keep `SetServiceProvider`.
5. Do **not** invent `IConfigRoot`/`IComponentConfig` in the abstractions package until the
   target config system (Level 3) is implemented; put them in the new `Configuration` package.

---

## 1.4 Verification checklist

- [ ] No `Mono.Options` reference in `Xpleria.LightFrame.Abstractions`.
- [ ] All abstractions build against `Microsoft.Extensions.*` only.
- [ ] Element lifecycle (Init → … → Complete, Shutdown) documented and unchanged.
- [ ] `IModule` no longer exposes a CLI `OptionSet`.
- [ ] `IElement` still declares no `ShutdownAsync`; `IPlugin` still stops via `DisableAsync` only.
- [ ] `IModule` declares no mandatory `LoadedComponents`/`LoadedPlugins` (a module may have none).
- [ ] Decision recorded: the generic `IModule<TComponent>`/`IModule<TComponent,TPlugin>` hierarchy is kept.
- [ ] DI hooks (`ConfigureServices`, `SetServiceProvider`) remain sync; no `ConfigureModuleAsync` added.