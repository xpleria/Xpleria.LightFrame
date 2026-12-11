# Light Frame — Lifecycle Hook Analysis

> **Historical (superseded; status checked 2026-12-04).** This analysis was written before the
> modernization branch, and the lifecycle work it called for has since been implemented. The
> findings below describe the old code, not the current code. For example,
> `BaseApplication.ShutdownAsync` now shuts down every module and then calls `OnShutdownAsync`, and
> initialization ends in `OnInitAsync`. See `docs/upgrade/01-Core-Abstractions.md` and the source.

## 1. What's actually there today

I read `BaseApplication`, `BaseModule` → `BaseModule<TComponent>` → `BaseModule<TComponent,TPlugin>`, `ConsoleModule<T,P>`, `WebModule<T,P>`, `SelfHostModule<T,P>`, `CloudModule<T,P>`, `ConsoleComponent`, `ConsolePlugin`/`WebPlugin`, and the `GenericService<TApplication>` host. There are **three different template-method implementations of "Init"** in the library, and they don't agree with each other. That's the root of the inconsistency you're sensing.

### Pattern A — Application (`BaseApplication`)

```
IApplication.InitAsync (non-virtual, on BaseApplication itself)
 └─ TryBeginInit()            // sets IsInitialized = true, scans modules/plugins
 └─ TryHandleHelpRequest()    // short-circuits on --help
 └─ RunInitPipelineAsync()
     ├─ InitCommandLineOptions()
     ├─ InitConfigAsync()
     ├─ InitModulesAsync()
     └─ OnInit()              // <-- the only overridable hook, sync, fires last
```

- `IsInitialized` is a `protected bool` set inside a **private** method (`TryBeginInit`), before any actual work happens. A derived class cannot set it, read the *moment* it flips, or hook in before it's set.
- There is exactly **one** hook: `OnInit()`, synchronous, called only after everything else (config, modules) has finished. There's no "before" hook — anything that needs to run before module scanning has nowhere to go except the constructor.
- `OnExit()` exists as a `protected virtual void` — but **nothing in the whole codebase calls it**. It's dead. `CloudApplication`/`WebApplication`/`SelfHostApplication` never override or invoke it.
- `ShutdownAsync()` on `BaseApplication` is `virtual … => Task.CompletedTask`. **No Application subclass overrides it.** The XML doc on `IFirstClassElement.ShutdownAsync` claims shutdown "cascades `DisablePluginsAsync` to every loaded module" — that's aspirational documentation for behavior that doesn't exist. `GenericService<TApplication>.StopAsync` calls `Application.ShutdownAsync()`, which is a no-op, so **modules/components/plugins are never actually shut down** when the host stops.

### Pattern B — Module (`ConsoleModule<T,P>` vs `WebModule<T,P>` vs `SelfHostModule<T,P>` vs `CloudModule<T,P>`)

`BaseModule.InitAsync` is declared `public virtual Task InitAsync(...) => Task.CompletedTask;` — open for override, no state tracking, no guard. Every concrete module hierarchy re-implements the whole pipeline itself, and they don't agree:

| | `ConsoleModule<T,P>` | `WebModule<T,P>` | `SelfHostModule<T,P>` | `CloudModule<T,P>` |
|---|---|---|---|---|
| `InitAsync` modifier | `sealed override` | `override` (not sealed) | `sealed override` | `sealed override` |
| Calls `base.InitAsync`? | n/a (base is `BaseModule<T,P>`, which is `=> Task.CompletedTask`) | n/a | yes → `WebModule.InitAsync` | yes → `WebModule.InitAsync` |
| Does `LoadAllPlugins/LoadAllComponents` | ✅ | ❌ (only calls `ConfigureSettings`) | ✅ | ✅ |
| Builds its own `IServiceCollection` | ✅ (`services.BuildServiceProvider()`) | ❌ | ❌ (host builds it via `ConfigureServicesInternal`) | ❌ (host builds it via `ConfigureServicesInternal`) |
| Waits for host to actually be listening before continuing | n/a, no host | n/a | **No** — fire-and-forget (`this.Host = SelfHost.RunAsync(...)`, then immediately proceeds) | **Yes** — awaits `webHostStartedTcs` before continuing |
| Calls `OnInitAsync` hook | ✅ | ❌ | ✅ | ✅ |
| `IsInitialized`/re-entrancy guard | ❌ none | ❌ none | ❌ none | ❌ none |

Two concrete problems fall out of this table:

1. **`SelfHostModule` and `CloudModule` disagree on whether "initialized" means "the web host has actually started"** — Cloud waits for `webHostStartedTcs`, SelfHost doesn't. That's a real behavioral bug, not just style: a `SelfHostModule`'s components/plugins get `OnInitAsync`/`InitComponentsAsync` called while the Kestrel host may not have bound its port yet.
2. **None of the four module base classes protect against double-initialization**, unlike `ConsoleComponent`/`ConsolePlugin` one level down, which both guard themselves. A module is the *one* level in the hierarchy most likely to have `InitAsync` invoked twice by accident (e.g. a bug in module scanning, or a future retry-on-failure feature), and it's exactly the level with no guard.

### Pattern C — Component / Plugin (`ConsoleComponent`, `ConsolePlugin`)

These two are actually the **best-designed** lifecycle in the codebase, and close to what you're describing:

```csharp
// ConsoleComponent
public async Task InitAsync(CancellationToken ct = default)   // NOT virtual — can't be overridden
{
    if (this.IsInitialized) { log error; return; }             // guard
    if (this.ServiceProvider is null) throw ...;                // precondition
    await this.OnInitAsync(ct).ConfigureAwait(false);           // single hook
    this.IsInitialized = true;                                  // set by the base, after success
}
protected virtual Task OnInitAsync(CancellationToken ct) => Task.CompletedTask;
```

`ConsolePlugin` does the identical thing, with one cosmetic difference: its init flag is a **private, unexposed** field `isInitialized`, while `ConsoleComponent`'s is `protected bool IsInitialized`. Same pattern, different visibility — a small but real inconsistency (a plugin subclass can't even read whether it's initialized; a component subclass can).

`ConsolePlugin.EnableAsync`/`DisableAsync` follow a *different* ordering convention than Init: they set `this.IsEnabled = true/false` **before** calling the hook (`OnEnableAsync`/`OnDisableAsync`) and check the hook's boolean return afterward — so if the hook fails, `IsEnabled` has already flipped and stays flipped. Compare that to `IsInitialized`, which is only set **after** the hook succeeds. Two flags on the same class, two different "when do we commit the state" rules.

---

## 2. Direct answers to your two questions

### "Should you have OnBeforeInit / Initialize / OnAfterInit, without the possibility of overriding Init itself?"

**Don't add three hooks by default — the codebase already shows you don't need them, and the two best-behaved classes (`ConsoleComponent`, `ConsolePlugin`) prove one hook is enough.** A three-hook `OnBeforeInit → Initialize → OnAfterInit` split earns its complexity only when derived classes genuinely need to run code in a phase your base class also needs to run code in (so ordering must be explicit and split), and nothing here has that shape — a single `OnInitAsync(cancellationToken)` covers "everything the derived class needs to run once its preconditions are satisfied."

Where a second phase *is* structurally justified is **Module**, because it already implicitly has two phases baked into the existing (inconsistent) implementations:

- **Configure phase** — registering DI services, computing settings, deciding what components/plugins are eligible (`ConfigureServices`, `ConfigureSettings`, `IsPluginConflicted`). This has to happen *before* a service provider exists.
- **Post-init phase** — everything that needs a live `ServiceProvider`/running host (`OnInitAsync`, then cascading into components/plugins).

So for Module specifically, I'd recommend **two** named hooks, not three, and neither is a bare "before/after" pair around a black box — they're named for what they actually are:

```
OnConfigureServices(IServiceCollection services)   // sync, DI-only, no I/O — mirrors IComponent.ConfigureServices' own doc comment
OnInitAsync(CancellationToken ct)                   // async, everything else
```

That's precisely what `ConsoleModule<T,P>` already does today, just without a name for the first phase and without it being enforced by a `sealed` base for every host type.

**`InitAsync`/`Init` itself should never be overridable — it should be `sealed` (or, better, non-virtual entirely, as `ConsoleComponent`/`ConsolePlugin` already do) everywhere in the hierarchy, defined exactly once.** Every class that currently reimplements the pipeline (`ConsoleModule`, `WebModule`, `SelfHostModule`, `CloudModule`) is duplicating logic that should live in one place, with only the truly host-specific step (start Kestrel / build the cloud host / do nothing) exposed as a protected hook.

### "Where should `IsInitialized = true` be set? Who should do this?"

**It must be set by the base class's own sealed template method, in exactly one place, after the override hook has completed successfully — never by the derived class, and never before the hook runs.** `ConsoleComponent` and `ConsolePlugin` already get this right. `BaseApplication` gets the *timing* wrong (flips it before any work starts, inside a private pre-check method rather than the pipeline itself) and `BaseModule`'s whole hierarchy doesn't track it at all. The fix is:

1. Give `IElement` (or a shared internal base) one canonical protected `bool IsInitialized { get; private set; }`, always `protected`, never `private`, so every level of the hierarchy (Application, Module, Component, Plugin) exposes it the same way to its own subclasses.
2. The sealed `InitAsync` template method — and only it — sets it to `true`, as its last statement, after `OnInitAsync` (or `OnInit`) returns without throwing.
3. The same template method is what checks it on entry and short-circuits (log + return, matching the existing `ConsoleComponent`/`ConsolePlugin` behavior) rather than re-running `OnInitAsync`.
4. Apply the identical rule to `IsEnabled` on plugins: flip it after `OnEnableAsync`/`OnDisableAsync` succeeds, not before, so it can't get stuck in a state the hook itself rejected.

---

## 3. Recommended minimum hook set per class

| Class | Sealed/non-overridable entry point | Override hook(s) | State flag, set where |
|---|---|---|---|
| `IApplication` (`BaseApplication`) | `InitAsync()` *(already non-virtual — keep)* | `OnInitAsync(ct)` *(make async; currently sync `OnInit()`, forcing anything genuinely async into a fire-and-forget)* | `IsInitialized` — set at the end of the pipeline, not in `TryBeginInit` |
| | `ShutdownAsync()` — **needs to become a real sealed pipeline**, not a no-op | `OnShutdownAsync(ct)` | cascades to `LoadedModules` first (fixes the doc/behavior mismatch), then calls the hook |
| `IModule` (shared base for Console/Web/SelfHost/Cloud) | `InitAsync()` — **move the whole pipeline here, once, sealed** | `OnConfigureServices(services)`, `OnStartHostAsync(ct)` *(no-op for Console; starts Kestrel/CloudHost for Web-family — this is the one truly host-specific step)*, `OnInitAsync(ct)` | `IsInitialized`, set once, guarding re-entry — currently absent everywhere |
| | `ShutdownAsync()` *(already reasonably consistent: cascades to components then plugins)* | `OnShutdownAsync(ct)` | n/a, keep as is |
| `IComponent` (`ConsoleComponent`) | `InitAsync()` *(already correct — keep as the model to copy)* | `OnInitAsync(ct)` | `IsInitialized`, `protected`, set after hook succeeds — already correct |
| `IPlugin` (`ConsolePlugin`) | `InitAsync()` *(already correct)* | `OnInitAsync(ct)` | rename private `isInitialized` → `protected bool IsInitialized` to match Component |
| | `EnableAsync()`/`DisableAsync()` | `OnEnableAsync(ct)`/`OnDisableAsync(ct)` | flip `IsEnabled` **after** the hook returns `true`, matching the Init ordering rule |

---

## 4. Concrete defects worth fixing regardless of the hook redesign

1. **`SelfHostModule<T,P>` doesn't await host start-up** the way `CloudModule<T,P>` does — components/plugins can be told they're initialized before the port is actually bound. Straightforward fix once both share one sealed pipeline with an `OnStartHostAsync` hook.
2. **`BaseApplication.OnExit()` is unreachable dead code.** Either wire it into a real shutdown path or remove it — right now it's documentation of a feature that doesn't exist.
3. **No `IApplication` subclass shuts its modules down.** `IFirstClassElement.ShutdownAsync`'s XML doc describes cascading behavior that `BaseApplication` never implements. This is the highest-impact fix on this list: as written, stopping the host (`GenericService.StopAsync` → `Application.ShutdownAsync`) leaks whatever modules/components/plugins were holding open (connections, file handles, background workers) exactly as the `IPlugin.DisableAsync` doc comment warns about.
4. **`BaseModule.Icon => string.Empty;` is non-virtual**, so no module — Console, Web, SelfHost, or Cloud — can ever set its own icon, unlike `Application`/`Component`/`Plugin`, which all expose a settable one. Minor, but worth a one-line fix while you're standardizing the class.

I'd suggest tackling this in two passes: first collapse Module's four duplicated `InitAsync` implementations into one sealed pipeline on `BaseModule<TComponent,TPlugin>` (this alone fixes the SelfHost/Cloud discrepancy and adds the missing `IsInitialized` guard), then do the smaller Application-level fixes (real `OnInitAsync`, cascading `ShutdownAsync`, drop or wire up `OnExit`). Want me to draft the actual C# for the unified `BaseModule<TComponent,TPlugin>.InitAsync` template method next?
