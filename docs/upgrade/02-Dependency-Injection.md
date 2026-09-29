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

### A. Discovery — `MetadataLoadContext` for scan, lazy load for use

Do not `LoadFrom` to *inspect*. Use `MetadataLoadContext` (reflection-only, never executes
code) to read types, then register the assembly's types by `AssemblyLoadContext` when actually
instantiated:

```csharp
using System.Reflection;
using System.Reflection.Metadata; // System.Reflection.MetadataLoadContext package

var resolver = new PathAssemblyResolver(Directory.GetFiles(folder, "*.dll"));
using var mlc = new MetadataLoadContext(resolver);
var asm = mlc.LoadFromAssemblyPath(dll);
var candidates = asm.GetTypes()
    .Where(t => typeof(TType).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract);
// don't instantiate here — register lazily
```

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

Keyed + decorator support keeps options open for multi-module scenarios (each module gets its
own scoped provider) without custom code.

### C. Plugin isolation — `AssemblyLoadContext` per module

For genuinely loadable/unloadable plugins, use a dedicated, **collectible** ALC per module:

```csharp
public sealed class ModuleLoadContext : AssemblyLoadContext, IDisposable
{
    private readonly AssemblyDependencyResolver _resolver;
    public ModuleLoadContext(string pluginPath)
        : base(isCollectible: true)
        => _resolver = new AssemblyDependencyResolver(pluginPath);

    protected override Assembly? Load(AssemblyName name)
        => _resolver.ResolveAssemblyToPath(name) is { } p
            ? LoadFromAssemblyPath(p) : null;
}
```

Load each plugin assembly into its own context and register the loaded types. `Unload()` on the
context releases the plugin. Replace the global `AppDomain.AssemblyResolve` hook with
`AssemblyLoadContext.Resolving` on the *module* context so resolution is scoped, not global.

> Scope note: full per-module ALC isolation is only worth it when you actually need runtime
> plugin reload. If you don't, `MetadataLoadContext` discovery + lazy load (2.2.A) is the
> minimal, AOT-safe fix. Adopt ALC isolation when reload/unload is a real requirement.

### D. AOT / trim friendliness

- Prefer source-generated DI (`AddSingleton` with closed generic) or configure the AOT toolchain
  for dynamic registration if plugins must remain dynamic.
- Remove the DEBUG `~/.nuget/packages` probing path — it is not portable.
- If `GetTypes()` scanning must remain (some dynamic hosts), annotate the entry types with
  `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)]` and document the
  AOT constraint honestly rather than promising NativeAOT support you haven't verified.

---

## 2.3 Migration steps

1. Add **Scrutor 7.0.0** and **System.Reflection.MetadataLoadContext** (net10.0 aware) to
   `Directory.Packages.props`.
2. Rewrite `ScanRegistrations<TType>` to `MetadataLoadContext` for inspection; switch
   registration to `services.Scan(...)`.
3. Remove the `AppDomain.CurrentDomain.AssemblyResolve` hooks from `ServiceFactory.RunAsync`,
   `Topshelf.ServiceFactory.Run`, `CloudService.RunAsync`; replace with scoped
   `ModuleLoadContext` resolving (2.2.C) or delegate-based discovery.
4. Remove the DEBUG `~/.nuget/packages` probing path from `AssemblyResolver`.
5. Keep `AddApplication<TApplication>` (it's clean); move it into a `ServiceCollectionExtensions`
   with a `ConfigureApplication<TApplication>()` name.

---

## 2.4 Verification checklist

- [ ] `dotnet build` passes with Scrutor + MetadataLoadContext; Release is warning-free.
- [ ] No `Assembly.LoadFrom`/`Assembly.LoadFile`/`AppDomain.AssemblyResolve` in production paths.
- [ ] Plugin/module discovery no longer aborts on one bad assembly (per-assembly isolation).
- [ ] DEBUG `~/.nuget/packages` probing removed.
- [ ] Optionally: a runtime-reload test loads a plugin, instantiates a component, then `Unload()`
      succeeds.
- [ ] Registering the same plugin twice across modules does not collide (keyed/scoped lifetime).