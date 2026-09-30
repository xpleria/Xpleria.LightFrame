# Level 2 — Dependency Injection & Assembly Loading

## 2.1 Current state (verified)

Discovery and registration are centralized in `DefaultConfiguration` (`DependencyInjection/
DefaultConfiguration.cs`). The real mechanisms:

**Registration entry** — `GenericService<TApplication>.ConfigureBaseServices` calls, in order:
`DefaultConfiguration.AddApplication<TApplication>`, `AddConsoleHelp`, `AddModulesAndPlugins`,
then `AddLogging`.

```csharp
public static void AddApplication<TApplication>(IServiceCollection services)
    where TApplication : class, IApplication, IApplicationContext
{
    services.AddSingleton<TApplication>();
    services.AddSingleton<IApplication>(x => x.GetRequiredService<TApplication>());
    services.AddSingleton<IApplicationContext>(x => x.GetRequiredService<TApplication>());
}
```

**Module/plugin/component discovery** — `AddModulesAndPlugins` scans, in order:
1. `AppContext.BaseDirectory` → `ScanRegistrations<IModule>`, `<IPlugin>`, `<IComponent>`.
2. `Constants.ModulesFolderPath` (e.g. `Modules`); then `Constants.PluginsFolderPath`
   (`Modules/Plugins`).
3. Per-module: `Modules/{module}` (IModule + IComponent), then each subfolder except
   `Dependencies` (`Modules/{module}/{plugin}` → IPlugin). Dependencies are expected at
   `Modules/{module}/Dependencies` and `Modules/{module}/{plugin}/Dependencies`.

`ScanRegistrations<TType>`:

```csharp
foreach (var dll in Directory.GetFiles(folder, "*.dll"))
{
    var assembly = Assembly.LoadFrom(dll);          // <-- loads into memory
    foreach (var type in assembly.GetTypes()
        .Where(t => typeof(TType).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract))
    {
        services.AddSingleton(typeof(TType), type); // <-- manual reflection registration
    }
}
```

### 2.1.1 Known bugs in the scanner (fix now, independently of the rewrite)

The "Dependencies excluded" behavior described above is **not what the code does** — two cheap
bugs in `DefaultConfiguration.AddModulesAndPlugins` should be fixed immediately, before the Phase 2
rewrite, so the docs and behavior agree:

1. **`Directory.GetDirectories(moduleFolder).Where(f => f != Constants.DependenciesFolderName)`**
   compares a **full path** (`Modules/foo/Dependencies`) to a **bare folder name** (`Dependencies`),
   so it never excludes the dependencies folder. Folders named `Dependencies` are scanned as if
   they were plugins. Fix: compare the leaf name —
   `.Where(d => Path.GetFileName(d) != Constants.DependenciesFolderName)`.
2. **The early `return` when `Modules/Plugins` is missing skips the per-module scan entirely.**
   After scanning `Modules/Plugins`, the method does `if (!Directory.Exists(PluginsFolderPath)) return;`,
   which returns *before* the `Modules/{module}` and `Modules/{module}/{plugin}` loops. So a
   deployment with modules but no `Modules/Plugins` folder never discovers per-module
   modules/components/plugins. Fix: guard the `PluginsFolderPath` scan without returning —
   `if (Directory.Exists(Constants.PluginsFolderPath)) { ScanRegistrations<IPlugin>(...); }`.
3. **A bare `catch { /* ignore bad assemblies */ }` around each DLL swallows every failure.** The
   scan currently hides load errors, missing dependencies, `BadImageFormatException`, and the
   `ReflectionTypeLoadException` of point 4 — a module can silently not register and the only symptom is
   a missing type at resolution time. Log the assembly path and the reason at **warning**, and keep
   going. Note this is the *same* premise as 2.2.A: handling failures per assembly is right, handling
   them *silently* is not.
4. **`GetTypes()` drops every valid type in the assembly, and the base-directory scan makes that
   expensive.** One `ReflectionTypeLoadException` discards all the good types from that DLL because
   `GetTypes()` throws before any type is used — fix by filtering `e.Types` (2.2.A). Separately,
   step 1 above loads **every `*.dll` in `AppContext.BaseDirectory`** (framework and dependency
   assemblies included) and calls `GetTypes()` on each. That is existing behavior, not a plan error,
   but the **shared-assembly rule from 2.2.C** must be applied to the scan too, not only to the
   module load context: the same "defer `Abstractions`/`Microsoft.Extensions.*` to the default context"
   decision cuts the failure surface here as well. Today nothing filters, so every framework assembly
   gets loaded and reflected over.

These two fixes are **untested** — the only test file is `ConstantsTests.cs` (Level 8.C specifies the
regression tests, and Phase 0 commits them first).

**Assembly resolution** — `ServiceFactory.RunAsync`, `Topshelf.ServiceFactory.Run`, and
`CloudService.RunAsync` all hook `AppDomain.CurrentDomain.AssemblyResolve +=
AssemblyResolver.ComponentResolver`. The handler loads resolved assemblies with
`Assembly.LoadFile`, probing `AppContext.BaseDirectory`, `ModulesFolderPath`,
`ModulesFolderPath/DependenciesFolderName`, a recursive scan, and (DEBUG-only) `~/.nuget/packages`.

**Pattern index (confirmed):** reflection scanning via `Assembly.LoadFrom` + `GetTypes()`,
registration via fed manual `AddSingleton`, resolution via `AppDomain.AssemblyResolve` +
`Assembly.LoadFile`. **No** `MetadataLoadContext`, **no** Scrutor, **no** `AssemblyLoadContext`
custom contexts, **no** keyed/decorator services anywhere.

### Why this is the biggest blocker in the codebase

- `Assembly.LoadFrom` loads assemblies into the default ALC and locks them — cannot unload
  plugins at runtime.
- `assembly.GetTypes()` executes type initializers; a single bad assembly aborts the whole scan.
  The code swallows exceptions ("ignore bad assemblies"), which hides real failures.
- `AppDomain.AssemblyResolve` + `Assembly.LoadFile` is global, not scoped, and breaks trimming
  and NativeAOT. The DEBUG path reading `~/.nuget/packages` is a machine-dependent hack.
- Single-instance enforcement elsewhere uses process-name counting, not a mutex (Level 5).

---

## 2.2 Target state (modernized)

### A. Discovery — load once, survive per-type failures (drop `MetadataLoadContext`)

**Recommendation: do not use `MetadataLoadContext` here — it buys almost nothing and introduces new
failure modes.** With the plan's own caveats (name-based matching is a heuristic; MLC cannot register
anything; Scrutor is not trim-safe anyway) MLC is not the AOT story it was presented as, and:

- **`PathAssemblyResolver` alone is insufficient.** MLC needs the *core* assembly
  (`System.Private.CoreLib`, i.e. `typeof(object).Assembly.Location`) plus the framework reference
  set to resolve anything. `new PathAssemblyResolver(Directory.GetFiles(folder, "*.dll"))` — only the
  plugin folder — throws as soon as a type references a BCL type. You would have to hand-assemble the
  full reference set, per folder.
- **Even with the full reference set it only *pre-filters*.** MLC would give you a parallel type
  universe you cannot register, so you would still do the real load below — a second pass for no
  benefit here.

**What actually fixes "one bad assembly/type aborts the scan"** is loading for real and handling
`ReflectionTypeLoadException` per type. `Assembly.GetTypes()` throws that exception but exposes the
types it *did* load via `e.Types` (with `null` holes); filter those out and continue:

```csharp
using System.Reflection;

static IEnumerable<Type> SafeTypes(Assembly assembly)
{
    try
    {
        return assembly.GetTypes();
    }
    catch (ReflectionTypeLoadException ex)
    {
        // e.Types contains nulls for the types that failed to load — keep the rest.
        return ex.Types.Where(t => t is not null)!;
    }
}

var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);   // or a per-module ALC (C)
foreach (var type in SafeTypes(assembly)
    .Where(t => t.IsClass && !t.IsAbstract && typeof(TType).IsAssignableFrom(t)))
{
    // register `type` — real runtime type, real assignability check
}
```

Wrap the per-assembly load in `try/catch` as well so a genuinely broken assembly is skipped
(and **logged** — the current code's silent `catch {}` is what hides failures). This gives the same
"one bad assembly is isolated" guarantee without MLC's reference-set problem, and keeps a single load.

> `MetadataLoadContext` is **dropped** (2.2.A above) — it needs a complete `PathAssemblyResolver`
> including the runtime's core assembly, gives a parallel type universe you cannot register, and even
> when it works it only *pre-filters*, so you still do the real load. The `try/catch` +
> `ReflectionTypeLoadException` handling is the whole fix; do not reintroduce MLC as a pre-filter.

### B. Registration — delegate to a scanning library instead of hand-rolled reflection

Adopt **Scrutor 7.0.0** for convention-based registration (it wraps the same
`IServiceCollection` model, supports lifetimes, generics, exclusion filters, and keyed +
decorator registration):

```csharp
services.Scan(scan => scan
    .FromAssemblies(assemblies)
    .AddClasses(c => c.AssignableTo<IModule>())
        .AsImplementedInterfaces().WithSingletonLifetime());
```

Keyed + decorator registration is useful for multi-implementation scenarios, but **it is not
container isolation.** Keyed services (`[FromKeyedServices]`, `AddKeyedSingleton`) register
multiple implementations of one service *in the same `IServiceProvider`* — they do not create a
per-module child container or prevent cross-module collisions.

> **Do not lose per-module DI isolation.** The journal calls this a key strength, and it is real:
> `BaseModule<TComponent,TPlugin>.OnStartHostAsync` builds a **separate `ServiceProvider`** per
> module (`services.BuildServiceProvider()`), which is what stops one module's registrations from
> leaking into another's. Scrutor's keyed services do not reproduce that. The target design must
> **keep the per-module provider** (built from a module-scoped `ServiceCollection`, or from
> `CreateScope()`/a dedicated provider factory) and use Scrutor only to *populate* the
> registrations inside it. If you drop the per-module provider in favor of a single root container
> plus keyed services, you have silently removed the isolation the journal credits as a strength —
> call that out as a deliberate trade-off, not an implementation detail.

### C. Plugin isolation — `AssemblyLoadContext` per module

For genuinely loadable/unloadable plugins, use a dedicated, **collectible** ALC per module:

```csharp
public sealed class ModuleLoadContext : AssemblyLoadContext
{
    private readonly AssemblyDependencyResolver _resolver;
    private readonly HashSet<string> _shared;

    public ModuleLoadContext(string modulePath, Assembly hostAssembly)
        : base(isCollectible: true)
    {
        _resolver = new AssemblyDependencyResolver(modulePath);
        // Contracts that MUST be unified with the host to be the same Type. Keep this list tight:
        // the host assembly + Abstractions + the Microsoft.Extensions.* *abstraction* packages
        // (DI/Configuration/Logging/Options/Hosting) that the host and plugin both implement against.
        _shared =
        [
            hostAssembly.GetName().Name!,
            "Xpleria.LightFrame.Abstractions",
            "Microsoft.Extensions.DependencyInjection.Abstractions",
            "Microsoft.Extensions.Configuration.Abstractions",
            "Microsoft.Extensions.Logging.Abstractions",
            "Microsoft.Extensions.Options",
            "Microsoft.Extensions.Hosting.Abstractions",
        ];
    }

    protected override Assembly? Load(AssemblyName name)
    {
        if (_shared.Contains(name.Name!))
        {
            return null;   // always the host's copy — otherwise IModule/IServiceCollection mismatch
        }

        // 1. Prefer whatever the default context already has (framework + host-shipped packages).
        try
        {
            return Default.LoadFromAssemblyName(name);
        }
        catch (FileNotFoundException) { /* not in the default context — fall through */ }
        catch (FileLoadException) { /* default found but could not load — fall through */ }

        // 2. Only then fall back to the plugin's own folder/version.
        return _resolver.ResolveAssemblyToPath(name) is { } p ? LoadFromAssemblyPath(p) : null;
    }
}
```

Three implementation constraints the naive version missed:

1. **Contracts must come from the default context** (return `null` for `_shared` names). Otherwise a
   plugin's `IModule`/`IComponent`/`IServiceCollection` are distinct `Type` objects from the host's,
   `IsAssignableFrom` fails, and registration silently finds nothing.
2. **Do not blanket-route every `System.*` / `Microsoft.Extensions.*` name to the default context.**
   The earlier draft did, which means a plugin that depends on a package the host does *not* ship
   (or a different version) fails instead of using its own copy in `Dependencies`. **Try the default
   context first, then the plugin path** (the `_shared` allow-list plus the try/catch above).
3. **`AssemblyDependencyResolver` expects a `.deps.json`** next to the entry assembly. LightFrame's
   flat `Modules/{module}/Dependencies` layout has none, so the resolver will not find those
   dependencies — you must either ship a `.deps.json` per module, pass a real entry-assembly path,
   or replace the resolver with an explicit probe over the `Dependencies` folder. Do not assume
   `AssemblyDependencyResolver` "just works" here.

Load each plugin assembly into its own context and register the loaded types. `Unload()` on the
context releases the plugin. Replace the global `AppDomain.AssemblyResolve` hook with
`AssemblyLoadContext.Resolving` on the *module* context so resolution is scoped, not global.

> Scope note: full per-module ALC isolation is only worth it when you actually need runtime
> plugin reload. If you don't, a single real load with `ReflectionTypeLoadException` handling (2.2.A)
> is the minimal fix — but it is **not** AOT-safe (Scrutor + `GetTypes()` are reflection based; see
> 2.2.E). Adopt ALC isolation only when reload/unload is a real requirement, and accept that
> reflection-based registration is incompatible with trimming/NativeAOT unless you move to
> source-generated registration.

### D. Container ownership for the web layer (an isolation trade-off, decided explicitly)

Per-module DI isolation is the property this level works hardest to preserve (2.2.B) — and
**host-owned serving collides with it**. Be explicit about which container serves what:

- **Today:** `WebModule.ConfigureServicesInternal` puts `AddControllersWithViews()`, `AddRouting()`,
  `AddCors()`, `AddSignalR()` (via `DefaultWebConfiguration.ConfigureWebServices`) into the collection
  handed to `SelfHost.RunAsync` — which builds **its own `HostBuilder`**. Controllers and hubs
  therefore resolve from *that* web host's container, not from the application's provider.
- **Target, model (1) host-owned** (5.2.1): the `WebApplication` is built by the host, so controllers
  and hubs resolve from the **host container**. Every module-scoped registration — the ones 2.2.B
  deliberately scopes away — becomes **invisible** to them.

**Decision: controllers and hubs are served by the host container.** Module-scoped registration keeps
its meaning for *module internals* (a module's own services, used by its components and its own code);
it is **not** a way to give a controller or hub a dependency. This is a real, deliberate reduction of
the guarantee that today's web layer has, and it must be recorded as such — not discovered later when
a controller's constructor fails to resolve.

Two things make it survivable:

1. **An explicit publish step with factory delegation.** Let a module *publish* specific services to the
   host container through a declaration collected at load (a `WebServiceDeclaration` alongside the
   mapping declarations, 6.2.0). The catch: **re-registering the same descriptor in the host container
   creates a second instance** — controllers would get a different singleton from the one the module's
   own components hold. Forward with **factories that delegate to the module provider** instead:

   ```csharp
   // The module publishes: "resolve this from MY provider".
   services.AddSingleton<IMyService>(sp => moduleProvider.GetRequiredService<IMyService>());
   ```

   Lazy resolution makes this safe: requests only arrive after init, by which time `moduleProvider`
   exists. State the rule explicitly — **forwarded services are delegating factories, never
   re-registrations** — and prefer this to registering everything at host scope "just in case".
2. **Keep model (2) through Phase 1.** The plan already sequences host-owned serving for later; while
   the module still owns its web host, today's container semantics are preserved exactly, so the web
   isolation decision is not forced early. Do not switch ownership and container scope in the same
   step — each is independently testable and each has its own failure mode.

Add a Level 8 test that pins this: a controller/hub resolves its dependencies under whichever model
is active, and (under model 1) a module-scoped-only service is shown to be *unavailable* to a
controller — proving the rule is enforced rather than assumed.

### E. AOT / trim friendliness

- Prefer source-generated DI (`AddSingleton` with closed generic) or configure the AOT toolchain
  for dynamic registration if plugins must remain dynamic. Be explicit that Scrutor-based scanning
  and `Assembly.GetTypes()` reflection are **not** AOT/trim-safe — the "AOT-safe" label applies only
  to a fully source-generated registration path, which is a separate design.
- Remove the DEBUG `~/.nuget/packages` probing path — it is not portable.
- If `GetTypes()` scanning must remain (some dynamic hosts), annotate the entry types with
  `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)]` and document the
  AOT constraint honestly rather than promising NativeAOT support you haven't verified.

---

## 2.3 Migration steps

1. **Apply the 2.1.1 scanner fixes now** (leaf-name `Dependencies` comparison; no early `return`
   before the per-module scan) — they are one-line changes and independent of the rewrite. **Commit the
   Level 8.C scanner regression tests in the same commit** (Phase 0, item 0): these are the only two
   fixes in the codebase with no coverage, and confirm both tests fail against the pre-fix code.
2. Add **Scrutor 7.0.0** to `Directory.Packages.props`. (**No `System.Reflection.MetadataLoadContext`**
   — see 2.2.A; it is dropped.)
3. Rewrite `ScanRegistrations<TType>` to load each assembly once, tolerate `ReflectionTypeLoadException`
   via `e.Types.Where(t => t != null)`, keep the real `typeof(TType).IsAssignableFrom` check, and use
   `services.Scan(...)` to populate registrations. Log — do not silently swallow — skipped assemblies.
   **Apply the 2.2.C shared-assembly rule to the base-directory scan as well** (2.1.1 #4): do not
   `GetTypes()` over framework/`Microsoft.Extensions.*` assemblies. Take the assembly source as an
   **injectable seam** (`Func<string, Assembly>`/`IAssemblySource`) so folder selection is testable
   without fixture assemblies (Level 8.C). **The seam is a behavior-preserving commit of its own, made
   *before* the tests** — the tests must then be shown failing against the buggy logic (temporarily
   revert the two fixes) and passing once the fixes are back (8.C / Phase 0 item 0).
4. Remove the `AppDomain.CurrentDomain.AssemblyResolve` hooks from `ServiceFactory.RunAsync`,
   `Topshelf.ServiceFactory.Run`, `CloudService.RunAsync`; replace with scoped `ModuleLoadContext`
   resolving (2.2.C) or delegate-based discovery.
5. **Preserve the per-module `ServiceProvider`.** Keep `BaseModule<TComponent,TPlugin>` building its
   own module-scoped provider; Scrutor only fills its registrations. Do not replace it with keyed
   services in a single root container (see 2.2.B).
6. Remove the DEBUG `~/.nuget/packages` probing path from `AssemblyResolver`.
7. Keep `AddApplication<TApplication>` (it's clean); move it into a `ServiceCollectionExtensions`
   with a `ConfigureApplication<TApplication>()` name.

---

## 2.4 Verification checklist

- [ ] The two 2.1.1 scanner bugs are fixed (dependencies folder excluded; per-module scan runs
      without a `Modules/Plugins` folder).
- [ ] `dotnet build` passes with Scrutor; Release is warning-free.
- [ ] No `Assembly.LoadFrom`/`Assembly.LoadFile`/`AppDomain.AssemblyResolve` in production paths.
- [ ] Discovery loads each assembly once and survives `ReflectionTypeLoadException` per type;
      skipped assemblies are logged, not silently swallowed.
- [ ] The base-directory scan **filters by the 2.2.C shared-assembly rule** instead of reflecting over
      every `*.dll` in `AppContext.BaseDirectory` (2.1.1 #4).
- [ ] **Scanner regression tests are in** (Level 8.C, Phase 0 item 0): `Modules/{m}/Dependencies` is not
      scanned, and a missing `Modules/Plugins` does not skip the per-module scan; both verified to fail
      against the pre-fix code. Folder selection is asserted through the **loader seam** (no copied
      fixture assemblies). The `LoadFrom` identity behaviour the seam avoids is **verified** on net10.0
      during this review (identical instance, first path reported in `.Location`; the probe is not
      checked into the repo). The tests share one
      `[Collection]` with `ConstantsTests` because all of them mutate the static `Constants`.
- [ ] **Scanner test ordering respected (Phase 0 item 0):** the injectable assembly source landed as a
      behavior-preserving commit **before** the tests; the tests were shown failing with the two fixes
      temporarily reverted; the temp tree carries empty placeholder `*.dll` files.
- [ ] **Examples policy honored** (Level 10): examples compile with the smallest edit and stay **outside**
      the shared build umbrella; a broken example fails the solution build the CI pipeline runs.
- [ ] **`ElementConfig` family classified** — `IElementConfig`, `ComponentConfig<,>`, `JsonConfig` and
      `IElement.ElementConfig` each carry a recorded shim/break decision (Level 1 §1.2.3 / Level 3.3.1
      step 9), with the
      `ComponentConfig<TDev,TUser>` → two-`IComponentConfig` before/after snippet.
- [ ] **Per-module DI isolation is preserved** — each module still gets its own `ServiceProvider`.
- [ ] Container ownership for the web layer is decided and documented (2.2.D): which container serves
      controllers/hubs, and that module-scoped-only services are unavailable to them (with an explicit
      publish step for web-facing services).
- [ ] `ModuleLoadContext` unifies only the `_shared` contract assemblies and tries the default
      context before the plugin folder for everything else.
- [ ] Plugin/module discovery no longer aborts on one bad assembly or one bad type.
- [ ] DEBUG `~/.nuget/packages` probing removed.
- [ ] Optionally: a runtime-reload test loads a plugin, instantiates a component, then `Unload()`
      succeeds.
- [ ] Registering the same interface implementation twice across modules does not collide.