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
- Even then it only *pre-filters*; you still do the real load below.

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

> If you later need to enumerate types *without* executing anything, `MetadataLoadContext` can come
> back — but only with a complete `PathAssemblyResolver` (core assembly + reference set), and only as
> a pre-filter feeding the real load above. It is not the minimal fix.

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
> 2.2.D). Adopt ALC isolation only when reload/unload is a real requirement, and accept that
> reflection-based registration is incompatible with trimming/NativeAOT unless you move to
> source-generated registration.

### D. AOT / trim friendliness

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
   before the per-module scan) — they are one-line changes and independent of the rewrite.
2. Add **Scrutor 7.0.0** to `Directory.Packages.props`. (**No `System.Reflection.MetadataLoadContext`**
   — see 2.2.A; it is dropped.)
3. Rewrite `ScanRegistrations<TType>` to load each assembly once, tolerate `ReflectionTypeLoadException`
   via `e.Types.Where(t => t != null)`, keep the real `typeof(TType).IsAssignableFrom` check, and use
   `services.Scan(...)` to populate registrations. Log — do not silently swallow — skipped assemblies.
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
- [ ] **Per-module DI isolation is preserved** — each module still gets its own `ServiceProvider`.
- [ ] `ModuleLoadContext` unifies only the `_shared` contract assemblies and tries the default
      context before the plugin folder for everything else.
- [ ] Plugin/module discovery no longer aborts on one bad assembly or one bad type.
- [ ] DEBUG `~/.nuget/packages` probing removed.
- [ ] Optionally: a runtime-reload test loads a plugin, instantiates a component, then `Unload()`
      succeeds.
- [ ] Registering the same interface implementation twice across modules does not collide.