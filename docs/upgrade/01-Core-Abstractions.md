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

> **`DisableAsync` does not unmap.** A disabled plugin's endpoints stay mapped and its services stay
> registered; the routes are gated and answer **404** while it is disabled (Level 6.2.0). Do not let
> "disable" be read as "remove from the pipeline" — the pipeline is built once, in the **pipeline
> moment** (1.2.1), and never rebuilt.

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

### 1.2.1 The initialization moments: compose → load → pipeline → start

The plan quietly depends on initialization happening at **several different moments**, and never names
them. Several decisions only make sense once they are separated:

- the scan/config registration must happen **before** `builder.Build()` (3.2.9(a), 3.2.4);
- module/plugin settings, mappings and conflicts need the **container**, so they cannot be resolved
  before `Build()` either (Level 6.2.0 — module constructors take an `IServiceProvider`);
- the **web pipeline** is built *after* `Build()`, from those settings;
- `InitAsync` runs **after** the container exists (Level 5 moves it into `IHostedService.StartAsync`)
  and does real I/O.

So make the split explicit — **four moments**:

**Moment 1 — Compose** (synchronous, before `Build()`):

- run the assembly scan; register modules/components/plugins **and `IComponentConfig` instances**;
- create/repair config files, add them to `IConfiguration`, bind options;
- register the **service-side** web pieces (`AddControllersWithViews`, `AddCors`, `AddSignalR`) with
  **deferred** option configuration — they must be registered now, but their content comes from the
  modules, which do not exist yet (Level 6.2.0).

**Moment 2 — Load** (*after* `Build()`, before the pipeline): resolve modules and plugins
from the container, run `ConfigureSettings`/`ConfigurePlugin`, resolve plugin web-path conflicts
deterministically. This is where the declarations come into existence — the module instance needs the
provider, so this **cannot** happen in compose. It is an explicit, idempotent step
(`ILoadableElement.LoadAsync` — see **1.2.2**), because today load lives *inside* the sealed
`InitAsync`.

> **Not "synchronous".** `LoadAsync` is an async API and is awaited to completion before the pipeline
> is built. In practice it does no I/O today and completes without yielding, but the plan must not
> *require* that: say "must run to completion before the pipeline is built", not "is synchronous".
> Callers must not depend on it completing inline.

**Moment 3 — Pipeline** (*after* load completes, before `RunAsync`): apply the
declarations to the built `WebApplication` — `app = builder.Build();` then `ConfigureAppInternal(app)`,
plus application parts and CORS policies resolved from the container. Synchronous.

**Moment 4 — Start** (asynchronous, in `IHostedService.StartAsync`): `InitAsync` for
application → modules → components/plugins — real I/O, connections, background work. Anything that
must happen *after* the server is listening goes in a **later** hosted service (ordered after the init
gate by registration order), never inside the init gate's `StartAsync`.

**The governing rule:** *anything required to construct the host pipeline must be **known before the
pipeline is built** (moment 3) — not "before `Build()`".* Moment 1 registers services; moment 2 turns
container-resolved modules into declarations; moment 3 consumes them. Web mappings cannot come from a
module's async `InitAsync`, but they **may** come from moment 2, which is after `Build()`. Level 5.2.1
states who owns the web server and where the deadlock test applies; Level 6.2.0 defines the mechanism.
The config bridge (3.2.9) still sits in moment 1, because `IConfiguration` must exist before `Build()`.

---

### 1.2.2 Element lifecycle contract for the load step

Moment 2 (load) is a **new step that something must call** — today load happens *inside*
`BaseModule<TComponent,TPlugin>.InitAsync`, which is `sealed override`, so it cannot simply be moved
by overriding:

```text
// today, inside InitAsync:  ConfigureModule() → LoadAllPlugins() → LoadAllComponents() → OnStartHostAsync() → …
```

So the plan adds an explicit, **idempotent, self-loading** step rather than a new lifecycle to obey.
Crucially, it must be **truly additive** — so the interface members carry **default implementations**
(net8.0+ supports them; both TFMs are fine):

```csharp
public interface ILoadableElement
{
    // Defaults exist so that adding this interface is a non-breaking, additive change:
    // an implementer that doesn't participate in loading compiles unchanged and is "already loaded".
    bool IsLoaded => true;
    Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public interface IModule : IFirstClassElement, ILoadableElement { /* still no components/plugins */ }
public interface IApplication : ILoadableElement { /* … */ }
```

> **Without the defaults this is a breaking change, not an addition.** A consumer implementing
> `IModule` (or `IApplication`) *directly* rather than via `BaseModule`/`BaseApplication` would fail to
> compile. If you would rather not rely on default interface members, the equivalent is to leave the
> interfaces alone and have the orchestrator test `module is ILoadableElement` — pick one and say
> which; do not call it additive without one of them. (Note a DIM can only be invoked through the
> interface, not a concrete class reference — the orchestration goes through `IModule`/`IApplication`,
> so that constraint is satisfied.)

`LoadAsync` runs `ConfigureModule()` (→ `ConfigureSettings`/`ConfigureSelfHostSettings`) then
`LoadAllPlugins()`/`LoadAllComponents()` and conflict resolution.

**Idempotence must be a cached `Task`, not an `IsLoaded` bool.** An `IsLoaded` guard races when
`InitAsync` and `LoadAsync` overlap; cache the load task once and have every caller await that same
task:

```csharp
private Task? _loadTask;
private readonly object _loadGate = new();

public bool IsLoaded => this._loadTask?.IsCompletedSuccessfully == true;

public Task LoadAsync(CancellationToken cancellationToken = default)
{
    // Single-flight: first caller creates the task, everyone else awaits it. No bool race.
    lock (this._loadGate)
    {
        return this._loadTask ??= this.LoadCoreAsync(cancellationToken);
    }
}
```

**And a failed load aborts startup and is never retried.** Because the faulted task is cached, every
caller observes the *same* exception instead of re-running the load; that matters because
`LoadedPluginsList`/`LoadedComponentsList` may already hold partial entries after a mid-way failure, so
a retry would duplicate them. Do not add cleanup-and-retry logic — fail the startup, loudly. State
this in the docs; it is the kind of thing that otherwise gets "fixed" badly later.

**And `InitAsync` keeps working unchanged, by loading itself if nobody else did:**

```csharp
public sealed override async Task InitAsync(CancellationToken ct = default)
{
    if (this.IsInitialized) { this.OnAlreadyInitialized(); return; }
    await this.LoadAsync(ct).ConfigureAwait(false);   // no-op if already loaded (single-flight task)
    await this.OnStartHostAsync(ct).ConfigureAwait(false);
    // …providers, OnInitAsync, InitComponents/Plugins, CompleteInitialization
}
```

That is what makes the change compatible with **both** models:

- **Model (2), Phases 1–4 (module owns the web host):** nothing calls `LoadAsync` externally, so load
  still happens inside `InitAsync` exactly as today. No behavior change until Phase 5.
- **Model (1), Phase 5 (host owns serving):** `BaseApplication` calls each module's `LoadAsync` in the
  load moment, before the pipeline is built; `InitAsync` then sees `IsLoaded` and skips the load.

`LoadAsync` is **additive** (a new capability with a safe default), so it belongs in the changelog as
an addition — *not* in Level 10's "broken deliberately" list. The application gets the matching
orchestration step (`IApplication.LoadAsync`), which is what walks its modules.

---

### 1.2.3 The `ElementConfig` family — classification (Level 10 shim/break lists)

`IElementConfig ElementConfig` is the config surface on `IElement`, and it is the one place where the
config story and the element contract overlap. Four things need a decision, and none of them currently
appear in Level 10's shimmed/broken lists:

| Item | What it actually is | Where it lives | Classification |
|------|--------------------|----------------|----------------|
| `IElementConfig` | Interface: a dev-config + user-settings *pair* (`IJsonConfig DevConfig`, `IJsonConfig UserSettings`). | `Xpleria.LightFrame.Abstractions` (`Config/IElementConfig.cs`) | **Broken deliberately** — the pair splits into **two** `IComponentConfig` registrations (Level 3.2.9). |
| `ComponentConfig<TDevConfig, TUserSettings> : IElementConfig` | Generic pair holder, `where T : IJsonConfig, new()`. | Core package (``Config/ComponentConfig`2.cs``) | **Broken deliberately** — replaced by two `IComponentConfig`s. |
| `JsonConfig : IJsonConfig` | **Abstract, Newtonsoft-based** base class (schema loading, `JsonConvert` serialize/deserialize/populate, `ConfigUpdated` fan-out). | Core package (`Config/JsonConfig.cs`) | **Broken deliberately** — shimming it means keeping Newtonsoft compat machinery, which Level 10 explicitly refuses. |
| `ElementConfig` | **Not a type** — it is the `IElement.ElementConfig` *property* (`BaseElement` defaults it to `new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>()`). | Abstractions (`IElement.cs`, `BaseElement.cs`) | **Dropped in the target** (the target element contract has no `ElementConfig`). This is the break; there is no shim. |

**Recommended default — the owner may override.** All four are **broken deliberately**, for one
consistent reason: `JsonConfig` is Newtonsoft-based and Level 10 already says not to keep Newtonsoft
compat machinery "just in case", so shimming any of this contradicts that policy. Examples get the
minimal edit under the **Examples policy** (Level 10).

**Before / after — derived from the real consumer** (`ExampleSelfHostModule` + `ExampleDevConfig`,
both verified in the repo):

```csharp
// BEFORE (today) — one pair object on the element, Newtonsoft-based config class.
public class ExampleSelfHostModule(IServiceProvider sp, ILogger<ExampleSelfHostModule> logger)
    : SelfHostModule<IComponent, IExamplePlugin>("Example Self Host Module", sp, logger)
{
    public override IElementConfig ElementConfig { get; protected set; }
        = new ComponentConfig<ExampleDevConfig, EmptyJsonConfig>();
}

public class ExampleDevConfig : JsonConfig          // Newtonsoft
{
    public string AnotherParameter { get; set; } = "another value";
    public string ConfigParameter { get; } = "some-value";   // get-only: not bindable
}

// AFTER (target) — the pair becomes two host-level IComponentConfig registrations (3.2.9).
// Dev config is not user-editable; user settings are exposed to the settings hub.
public sealed class ExampleDevConfig : IComponentConfig
{
    public bool UserEditable => false;
    public string AnotherParameter { get; set; } = "another value";
    public string ConfigParameter { get; init; } = "some-value";   // settable/init to bind
}

public sealed class ExampleUserSettings : IComponentConfig
{
    public bool UserEditable => true;
    // …the few settings users may change…
}

// The module no longer overrides ElementConfig; the configs are registered at host level and the
// 3.2.9 bridge makes them visible to the pre-Build() descriptor scan.
```

Note the incidental fix the migration forces: `ConfigParameter { get; }` is get-only and therefore
**not bindable** — the target needs `{ get; init; }` (or `set`). Worth calling out in the Phase 3
changelog so it does not look like gratuitous churn.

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
6. Add `ILoadableElement` to the abstractions package and put it on `IModule`/`IApplication` **with
   default implementations** (1.2.2) so the addition is genuinely non-breaking; implement `LoadAsync`
   in `BaseModule<TComponent,TPlugin>` by extracting the existing
   `ConfigureModule()` → `LoadAllPlugins()` → `LoadAllComponents()` block out of the sealed
   `InitAsync`, with a **single-flight cached `Task`** (not an `IsLoaded` bool) and **no retry on
   failure**. Add the matching `IApplication.LoadAsync` orchestration. Do this **before** the
   model-(1) switch so Phases 1–4 exercise it with unchanged behavior.
7. Record the **`ElementConfig` family classification** (1.2.3) in Level 10's shimmed/broken lists —
   `IElementConfig`, `ComponentConfig<,>` and `JsonConfig` are **broken deliberately**, and the
   `IElement.ElementConfig` property is **dropped**. Include the before/after snippet from
   `ExampleSelfHostModule`/`ExampleDevConfig` in the Phase 3 notes (the examples are the only real
   consumer of these APIs — see the Examples policy).

---

## 1.4 Verification checklist

- [ ] No `Mono.Options` reference in `Xpleria.LightFrame.Abstractions`.
- [ ] All abstractions build against `Microsoft.Extensions.*` only.
- [ ] Element lifecycle **changed and documented**: load moves to an explicit, idempotent
      `ILoadableElement.LoadAsync` (`IModule : IFirstClassElement, ILoadableElement`), and `InitAsync`
      self-loads when nothing called it — so model (2) behaves exactly as today and model (1) loads
      before the pipeline (1.2.2). `LoadAsync` is an **addition**, not a break.
- [ ] `IModule` no longer exposes a CLI `OptionSet`.
- [ ] `IElement` still declares no `ShutdownAsync`; `IPlugin` still stops via `DisableAsync` only.
- [ ] `IModule` declares no mandatory `LoadedComponents`/`LoadedPlugins` (a module may have none).
- [ ] Decision recorded: the generic `IModule<TComponent>`/`IModule<TComponent,TPlugin>` hierarchy is kept.
- [ ] DI hooks (`ConfigureServices`, `SetServiceProvider`) remain sync; no `ConfigureModuleAsync` added.