# Xpleria.LightFrame — Current State Technical Reference

> **Historical baseline (status checked 2026-12-04).** This reference describes the source as it was
> **before** the modernization branch. Later commits only touched its wording. Several sections no
> longer match the code. Examples: SignalR uses System.Text.Json, not `AddNewtonsoftJsonProtocol`
> (§5.9). The legacy config types in §6.2–§6.7 moved to the `Xpleria.LightFrame.NewtonsoftJson`
> package. `BaseElement`'s default config is `EmptyElementConfig` (§2.1). Applications shut down
> their modules (§2). For the current state, read the source, `README.md`, `docs/upgrade/` and
> `docs/consumers/`.

Ground-truth extraction from the source at `D:\Desk\Workspace\CS\Libs\Xpleria.LightFrame`.
All facts below are quoted from the code, not inferred. Each finding cites its source file.
Namespaces: `Xpleria.LightFrame`, `Xpleria.LightFrame.Abstractions`, `Xpleria.LightFrame.Config`,
`Xpleria.LightFrame.Web`, `Xpleria.LightFrame.SelfHost`, `Xpleria.LightFrame.Cloud`,
`Xpleria.LightFrame.NLog`, `Xpleria.LightFrame.Topshelf`, `Xpleria.LightFrame.SelfHost.Topshelf`.
No recommendations are made anywhere in this document.

---

## 1. Abstractions (`src/Xpleria.LightFrame.Abstractions/`)

### 1.1 Interface inventory (one-line purpose each)

| Interface | Full name / ns | Purpose |
|---|---|---|
| `IApplication` | `Xpleria.LightFrame` | An Application object: waits until initialization is complete. |
| `IApplicationContext` | `Xpleria.LightFrame` | Gets DI instances from the application's service provider; exposes config stores, events, environment, instance. |
| `IComponent` | `Xpleria.LightFrame` | Base interface for a module feature component (`IFirstClassElement`). |
| `IElement` | `Xpleria.LightFrame` | Common structure of application elements (name, type, config, icon, async init). |
| `IFirstClassElement` | `Xpleria.LightFrame` | `IElement` + orderly async shutdown. |
| `IModule` | `Xpleria.LightFrame` | An Application Module: exposes Mono.Options command-line options. |
| `IModule<TComponent>` | `Xpleria.LightFrame` | Module exposing loaded feature components. |
| `IModule<TComponent,TPlugin>` | `Xpleria.LightFrame` | Module exposing loaded components + plugins, plugin disable. |
| `IPlugin` | `Xpleria.LightFrame` | A plugin of a module: enable/disable, DI config, service-provider injection. |
| `IApplicationStartupConfig` | `Xpleria.LightFrame.Service` | Startup configuration passed into the application (ct, env, service info). |
| `IService` | `Xpleria.LightFrame.Service` | A service: started/stopped events, Start/Stop/Wait async. |
| `IService<TApplication>` | `Xpleria.LightFrame.Service` | `IService` typed to an `IApplication`; exposes `Application`. |
| `IServiceInfo` | `Xpleria.LightFrame.Service` | Service name / display name / description. |
| `IConfigStore` | `Xpleria.LightFrame.Config` | Common store for config of application, modules, plugins. |
| `IElementConfig` | `Xpleria.LightFrame.Config` | JSON config schema list: dev config + user settings. |
| `IJsonConfig` | `Xpleria.LightFrame.Config` | A config object: schema, reset, serialize, update, `ConfigUpdated` event. |

### 1.2 `IElement` — `src/Xpleria.LightFrame.Abstractions/IElement.cs`

```csharp
ComponentType ComponentType { get; }
IElementConfig ElementConfig { get; }
string? Icon { get; }
string Name { get; }
Task InitAsync(CancellationToken cancellationToken = default);
```
- `InitAsync` remark: "Elements that perform genuinely asynchronous work during initialization should override this member directly." (default interface method).
- Class XML doc: "An interface that defines the common structure of application elements."

### 1.3 `IFirstClassElement : IElement` — `.../IFirstClassElement.cs`

```csharp
Task ShutdownAsync(CancellationToken cancellationToken = default);
```
- Doc: "Shuts the application down in an orderly fashion: cascades
  `IModule<TComponent, TPlugin>.DisablePluginsAsync` to every loaded module." (The docstring references
  `IModule{TComponent, TPlugin}`.)

### 1.4 `IApplication : IFirstClassElement` — `.../IApplication.cs`

```csharp
Task WaitForInitializationAsync(CancellationToken cancellationToken = default);
```
- Doc: waits until initialization is complete; the token "does not cancel initialization itself." Remark: "Concrete applications should override this for a genuinely non-blocking wait (for example, completing a `TaskCompletionSource` instead of a `ManualResetEvent`)."

### 1.5 `IApplicationContext` — `.../IApplicationContext.cs`

Events and properties:
```csharp
event EventHandler<ConfigStoreUpdatedEventArgs> DevConfigStoreUpdated;
event EventHandler<ConfigStoreUpdatedEventArgs> UserSettingsStoreUpdated;
CancellationToken CancellationToken { get; }
string ConfigFolderPath { get; }               // doc: "base + folder + instance"
IConfigStore? DevConfigStore { get; }
HostingEnvironmentType HostingEnvironment { get; }
string Instance { get; }
string InstanceFolderName { get; }
IServiceProvider ServiceProvider { get; }
IConfigStore? UserSettingsStore { get; }
```
Methods:
```csharp
TConcreteType? GetModule<TConcreteType>() where TConcreteType : class, IModule;
TConcreteType? GetPlugin<TConcreteType>() where TConcreteType : class, IPlugin;
IDictionary<string, string> GetDevConfigSchemaList();     // key = fully qualified config obj name
IDictionary<string, string> GetUserSettingsSchemaList();  // key = fully qualified config obj name
Task NotifyAsync(string message, NotificationType notificationType);
Task NotifyAsync(string message, NotificationType notificationType, int duration);
```

### 1.6 `IComponent : IFirstClassElement` — `.../IComponent.cs`

```csharp
void ConfigureServices(IServiceCollection services);
void SetServiceProvider(IServiceProvider serviceProvider);
```
- Rem on `ConfigureServices`: "This intentionally has no async counterpart: registering services with an
  `IServiceCollection` is in-memory descriptor bookkeeping, never I/O, and ASP.NET Core's own
  `ConfigureServices` convention that this mirrors is sync-only too."

### 1.7 `IModule : IFirstClassElement` — `.../IModule.cs`

```csharp
using Mono.Options;
OptionSet CommandLineOptions { get; }
```
- `OptionSet` is from the `Mono.Options` package (pattern: **Mono.Options CLI**, shared with Core, see §6).

### 1.8 `IModule<TComponent> : (marker)` — `.../IModule\`1.cs`

```csharp
where TComponent : IComponent
IList<TComponent> GetLoadedComponents();
```
- Doc: "Gets the loaded feature components that implement the specified module-defined interface." Returns "A copy of the loaded components."

### 1.9 `IModule<TComponent, TPlugin> : IModule<TComponent>` — `.../IModule\`2.cs`

```csharp
where TComponent : IComponent
where TPlugin : IPlugin
Task<bool> DisablePluginsAsync();
IList<TPlugin> GetLoadedPlugins();
```

### 1.10 `IPlugin : IElement` — `.../IPlugin.cs`

```csharp
bool IsEnabled { get; }
bool CanDisable();
bool CanEnable();
void ConfigureServices(IServiceCollection services);   // same sync-only rem as IComponent
Task<bool> DisableAsync(CancellationToken cancellationToken = default);
Task<bool> EnableAsync(CancellationToken cancellationToken = default);
void SetServiceProvider(IServiceProvider serviceProvider);
```
- `DisableAsync` rem: "Plugins that release real resources (connections, file handles, background workers) when disabled should override this member instead."
- `SetServiceProvider` rem: "This is a lightweight field assignment (no I/O), so it intentionally has no async counterpart."

### 1.11 Service interfaces — `src/Xpleria.LightFrame.Abstractions/Service/`

**`IApplicationStartupConfig`** — `Service/IApplicationStartupConfig.cs`:
```csharp
CancellationToken CancellationToken { get; }
HostingEnvironmentType HostingEnvironment { get; }
IServiceInfo ServiceInfo { get; set; }
```

**`IService`** — `Service/IService.cs`:
```csharp
event EventHandler<EventArgs> Started;
event EventHandler<EventArgs> Stopped;
IServiceInfo? ServiceInfo { get; }
Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType,
    Action<IServiceCollection>? configureServices = null,
    Action<IServiceProvider>? onServiceProviderCreated = null,
    CancellationToken cancellationToken = default);
Task<bool> StopAsync(CancellationToken cancellationToken = default);
Task WaitForInitializationAsync(CancellationToken cancellationToken = default);
```
- `StartAsync` doc: "awaiting until application initialization has completed."
- Members are declared `public` explicitly inside the interface.

**`IService<TApplication> : IService`** — `Service/IService\`1.cs`:
```csharp
where TApplication : IApplication
TApplication? Application { get; }
```

**`IServiceInfo`** — `Service/IServiceInfo.cs`:
```csharp
string Description { get; set; }
string DisplayName { get; set; }
string Name { get; set; }
```

### 1.12 Config abstractions — `src/Xpleria.LightFrame.Abstractions/Config/`

**`IJsonConfig`** — `Config/IJsonConfig.cs`:
```csharp
event EventHandler<ConfigUpdatedEventArgs> ConfigUpdated;
string Schema { get; }
void ResetToDefaults();
string Serialize();
IJsonConfig UpdateConfig(string updatedJsonConfig);
```

**`IElementConfig`** — `Config/IElementConfig.cs`:
```csharp
IJsonConfig DevConfig { get; set; }
IJsonConfig UserSettings { get; set; }
```

**`IConfigStore`** — `Config/IConfigStore.cs`:
```csharp
IDictionary<string, IJsonConfig> List { get; }
```

### 1.13 Enums — `src/Xpleria.LightFrame.Abstractions/Enums/`

**`ComponentType`** — `Enums/ComponentType.cs`: `Application`, `Component`, `Module`, `Plugin`.
**`HostingEnvironmentType`** — `Enums/HostingEnvironmentType.cs`: `Development`, `Production`, `Staging`, `Testing`.
**`NotificationType`** — `Enums/NotificationType.cs`: `Error`, `Info`, `Success`, `Warning`.

---

## 2. Base classes & lifecycle hooks (`src/Xpleria.LightFrame/`)

### 2.1 `BaseElement : IElement` — `BaseElement.cs`

- Ctor: `protected BaseElement(string name, ComponentType componentType)` — throws `ArgumentException` ("Element name cannot be null or empty.") if name blank; initializes the base `Name` backing state without virtual setter dispatch and sets `ComponentType`.
- Properties:
  ```csharp
  public ComponentType ComponentType { get; }                       // get-only, set in ctor
  public virtual IElementConfig ElementConfig { get; protected set; }
      = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();
  public virtual string? Icon { get; set; } = string.Empty;
  public virtual string Name { get; protected set; }
  protected bool IsInitialized { get; set; }
  ```
- Lifecycle:
  ```csharp
  public virtual async Task InitAsync(CancellationToken cancellationToken = default)
  {
      if (this.IsInitialized) { this.OnAlreadyInitialized(); return; }
      await this.OnBeforeInitAsync(cancellationToken).ConfigureAwait(false);
      await this.OnInitAsync(cancellationToken).ConfigureAwait(false);
      this.CompleteInitialization();
  }
  protected void CompleteInitialization() => this.IsInitialized = true;
  protected virtual void OnAlreadyInitialized() { }
  protected virtual Task OnBeforeInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
  protected virtual Task OnInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
  ```
- **Hooks summary (BaseElement):** `InitAsync` → `OnBeforeInitAsync` → `OnInitAsync` → `CompleteInitialization`. No `OnStart`/`OnStop`/`Run` here — those names do not exist in this class. All three hooks are `virtual Task`.

### 2.2 `BaseFirstClassElement : BaseElement, IFirstClassElement` — `BaseFirstClassElement.cs`

- Ctor: `protected BaseFirstClassElement(string name, ComponentType componentType) : base(name, componentType)`.
- Lifecycle:
  ```csharp
  public virtual Task ShutdownAsync(CancellationToken cancellationToken = default)
      => this.OnShutdownAsync(cancellationToken);
  protected virtual Task OnShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
  ```
- **Hooks:** `ShutdownAsync` → `OnShutdownAsync`. No `OnStart`/`OnStop`/`Run` here.

### 2.3 `BaseModule : BaseFirstClassElement, IModule` — `BaseModule.cs`

- Ctor: `public BaseModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<BaseModule> logger)` — throws on blank name; sets `Logger`, and `ApplicationContext = applicationServiceProvider.GetRequiredService<IApplicationContext>()`.
- Members:
  ```csharp
  public virtual OptionSet CommandLineOptions { get; protected set; } = [];
  protected IApplicationContext ApplicationContext { get; }
  protected IServiceProvider? ServiceProvider { get; set; }
  protected ILogger Logger { get; }
  protected override void OnAlreadyInitialized()   // logs error "Module has already been initialized: {name}"
  protected virtual void AddLogging(IServiceCollection services) => DefaultConfiguration.AddLogging(services);
  protected virtual void ConfigureBaseServices(IServiceCollection services); // AddSingleton(this.ApplicationContext); AddLogging
  protected virtual void ConfigureServices(IServiceCollection services) { }  // empty override point
  ```
- `ConfigureBaseServices` logs trace then `services.AddSingleton(this.ApplicationContext);` then `this.AddLogging(services);`.

### 2.4 `BaseModule<TComponent> : BaseModule, IModule<TComponent>` — `BaseModule\`1.cs`

- Ctor: primary `BaseModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<BaseModule<TComponent>> logger)`; constraint `TComponent : IComponent`.
- Lists:
  ```csharp
  protected IList<TComponent> ConflictedComponentsList { get; private set; } = [];
  protected IList<TComponent> FailedComponentsList { get; private set; } = [];
  protected IList<TComponent> LoadedComponentsList { get; } = [];
  protected IList<TComponent> ScannedComponentsList { get; } = [];
  public IList<TComponent> GetLoadedComponents() => [.. this.LoadedComponentsList.OfType<TComponent>()];
  ```
- Lifecycle overrides:
  ```csharp
  public async override Task ShutdownAsync(CancellationToken cancellationToken = default);
      // base.ShutdownAsync, then per loaded component: component.ShutdownAsync, on exception log + remove + add to Failed
  protected virtual void ConfigureComponent(IServiceCollection services, TComponent component) { }
  protected override void ConfigureBaseServices(IServiceCollection services);  // base + per component ConfigureComponent+ConfigureServices
  protected virtual async Task InitComponentsAsync(CancellationToken cancellationToken = default);
  protected virtual IEnumerable<TComponent> IsComponentConflicted(TComponent component) => [];
  protected void LoadAllComponents();      // + Range from ServiceProvider.GetServices<IComponent>().OfType<TComponent>(), then SetUpComponent each
  protected void SetUpComponent(TComponent component);   // adds to LoadedComponentsList (alias-conflict follow-up is tracked in `agent-docs/Warning-Cleanup-OpenItems.md` §1); on error add to Failed + throw
  protected virtual void SetComponentServiceProviders(); // throws InvalidOperationException if ServiceProvider null; per component SetServiceProvider
  ```
- Note: `LoadAllComponents` pulls component registrations from `this.ApplicationContext.ServiceProvider.GetServices<IComponent>().OfType<TComponent>()`.
- `ConfigureBaseServices` on a component config error: removes component from Loaded, adds to Failed, **rethrows**.

### 2.5 `BaseModule<TComponent, TPlugin> : BaseModule<TComponent>, IModule<TComponent,TPlugin>` — `BaseModule\`2.cs`

- Ctor: primary; constraints `TComponent : IComponent`, `TPlugin : IPlugin`.
- Lists:
  ```csharp
  protected IList<TPlugin> ConflictedPluginsList { get; } = [];
  protected IList<TPlugin> FailedPluginsList { get; } = [];
  protected IList<TPlugin> LoadedPluginsList { get; } = [];
  protected IList<TPlugin> ScannedPluginsList { get; } = [];
  ```
- Interface members:
  ```csharp
  public async Task<bool> DisablePluginsAsync();   // per loaded plugin: plugin.DisableAsync(this.ApplicationContext.CancellationToken); returns bool succeeded
  public IList<TPlugin> GetLoadedPlugins() => [.. this.LoadedPluginsList.OfType<TPlugin>()];
  ```
- **Init pipeline (the full module init sequence) — `sealed override Task InitAsync`**:
  1. if `IsInitialized` → `OnAlreadyInitialized()` and return.
  2. `await OnBeforeInitAsync(ct)`
  3. `this.ConfigureModule();`
  4. `this.LoadAllPlugins();`
  5. `this.LoadAllComponents();`
  6. `await OnStartHostAsync(ct)` — sets `ServiceProvider` (see below)
  7. if `ServiceProvider is null` throw `InvalidOperationException("Cannot init module before setting service provider. Service provider is null.")`
  8. `this.SetPluginServiceProviders();`
  9. `this.SetComponentServiceProviders();`
  10. `await OnInitAsync(ct)`
  11. `await InitComponentsAsync(ct)`
  12. `await InitPluginsAsync(ct)`
  13. `this.CompleteInitialization();`
  Order note: components are initialized before plugins (`InitComponentsAsync` then `InitPluginsAsync`), while `ConfigureBaseServices` configures **plugins** in `BaseModule<TComponent,TPlugin>` and **components** in `BaseModule<TComponent>`.
- **Shutdown pipeline — `sealed override Task ShutdownAsync`**:
  1. `await base.ShutdownAsync(ct)` (→ component shutdown via `BaseModule<TComponent>`, then full-element).
  2. per loaded plugin: `await plugin.DisableAsync(ct)`; on exception log, remove plugin, add to `FailedPluginsList`.
- Hooks & helpers:
  ```csharp
  protected virtual void ConfigurePlugin(IServiceCollection services, TPlugin plugin) { }
  protected virtual void ConfigureModule() { }                                   // called before Load* in Init
  protected override void ConfigureBaseServices(IServiceCollection services);    // base + per plugin ConfigurePlugin+ConfigureServices; rethrows on error
  protected virtual async Task InitPluginsAsync(CancellationToken cancellationToken = default);
  protected virtual IEnumerable<TPlugin> IsPluginConflicted(TPlugin plugin) => [];
  protected virtual Task OnStartHostAsync(CancellationToken cancellationToken = default);  // default builds services + builds ServiceProvider
  protected void LoadAllPlugins();      // + Range from ServiceProvider.GetServices<IPlugin>().OfType<TPlugin>(); SetUpPlugin each
  protected void SetUpPlugin(TPlugin plugin);  // if IsPluginConflicted.Any() -> Conflicted; else add to Loaded; on error add to Failed + throw
  protected virtual void SetPluginServiceProviders();  // throws InvalidOperationException if ServiceProvider null
  ```
- **Default `OnStartHostAsync` (this is where module DI is actually composed for non-web modules):**
  ```csharp
  var services = new ServiceCollection();
  this.ConfigureBaseServices(services);
  this.ConfigureServices(services);
  this.ServiceProvider = services.BuildServiceProvider();
  return Task.CompletedTask;
  ```

### 2.6 `ConsoleComponent : BaseFirstClassElement, IComponent` — `ConsoleComponent.cs`

- Ctor: `(string componentName, IServiceProvider applicationServiceProvider, ILogger<ConsoleComponent> logger)`; `ComponentType.Component`; sets `ApplicationContext` (via `GetRequiredService<IApplicationContext>()`) and `Logger`.
- Members:
  ```csharp
  protected IApplicationContext ApplicationContext { get; }
  protected ILogger Logger { get; }
  protected IServiceProvider? ServiceProvider { get; private set; }
  public virtual void ConfigureServices(IServiceCollection services) { }
  public void SetServiceProvider(IServiceProvider serviceProvider) => this.ServiceProvider = serviceProvider;
  public sealed override Task InitAsync(...) => base.InitAsync(...);
  public sealed override Task ShutdownAsync(...) => base.ShutdownAsync(...);
  protected override void OnAlreadyInitialized()   // logs "Component has already been initialized: {name}"
  protected override Task OnBeforeInitAsync(...);  // throws InvalidOperationException if ServiceProvider null; then trace+CompletedTask
  protected override Task OnInitAsync(...) => Task.CompletedTask;
  ```

### 2.7 `ConsolePlugin : BaseElement, IPlugin` — `ConsolePlugin.cs`

- Ctor: `(string pluginName, IServiceProvider applicationServiceProvider, ILogger<ConsolePlugin> logger)`; `ComponentType.Plugin`; sets `ApplicationContext`, `Logger`.
- Members:
  ```csharp
  public virtual bool IsEnabled { get; protected set; }
  protected IApplicationContext ApplicationContext { get; }
  protected ILogger Logger { get; }
  protected IServiceProvider? ServiceProvider { get; private set; }
  public virtual bool CanDisable() => true;
  public virtual bool CanEnable() => true;
  public virtual void ConfigureServices(IServiceCollection services) { }
  public async Task<bool> DisableAsync(CancellationToken = default);   // OnDisableAsync -> IsEnabled=false
  public async Task<bool> EnableAsync(CancellationToken = default);    // OnEnableAsync -> IsEnabled=true
  public void SetServiceProvider(IServiceProvider serviceProvider);
      // throws InvalidOperationException "Module service provider has already been set." if already set
  public sealed override Task InitAsync(...) => base.InitAsync(...);
  protected override void OnAlreadyInitialized();  // logs "Plugin has already been initialized: {name}"
  protected virtual Task<bool> OnDisableAsync(CancellationToken = default) => Task.FromResult(true);
  protected virtual Task<bool> OnEnableAsync(CancellationToken = default) => Task.FromResult(true);
  protected override Task OnBeforeInitAsync(...);  // throws InvalidOperationException if ServiceProvider null
  ```

### 2.8 `ConsoleModule<TComponent,TPlugin> : BaseModule<TComponent,TPlugin>, IModule` — `ConsoleModule\`2.cs`

- Empty abstract class; primary ctor `(string moduleName, IServiceProvider applicationServiceProvider, ILogger<ConsoleModule<TComponent,TPlugin>> logger)`; `where TComponent : class, IComponent`, `where TPlugin : IPlugin`.

### 2.9 `ConsoleApplication : BaseApplication` — `ConsoleApplication.cs`

- Empty concrete class; primary ctor `(IServiceProvider serviceProvider, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger)`.

### 2.10 `BaseApplication : BaseFirstClassElement, IApplication, IApplicationContext` — `BaseApplication.cs`

- Primary ctor `(IServiceProvider serviceProvider, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger)`; element name from `applicationStartupConfig.ServiceInfo.Name`, `ComponentType.Application`.
- Backs `WaitForInitializationAsync` with a `TaskCompletionSource` (field `initializationTcs`, `TaskCreationOptions.RunContinuationsAsynchronously`); plus `bool initializationStarted`.
- Context members (implements IApplicationContext):
  ```csharp
  public event EventHandler<ConfigStoreUpdatedEventArgs>? DevConfigStoreUpdated;
  public event EventHandler<ConfigStoreUpdatedEventArgs>? UserSettingsStoreUpdated;
  public CancellationToken CancellationToken { get; } = applicationStartupConfig.CancellationToken;
  public string ConfigFolderPath => Path.Combine(Constants.ConfigFolderBasePath, Constants.ConfigFolderName, this.InstanceFolderName);
  public IConfigStore? DevConfigStore { get; private set; }
  public HostingEnvironmentType HostingEnvironment { get; } = applicationStartupConfig.HostingEnvironment;
  public string Instance { get; protected set; } = string.Empty;
  public string InstanceFolderName => Constants.GetInstanceFolder(Environment.GetCommandLineArgs());
  public IServiceProvider ServiceProvider { get; } = serviceProvider;
  public IConfigStore? UserSettingsStore { get; private set; }
  ```
- Module tracking (protected):
  ```csharp
  protected IList<IModule> ConflictedModules { get; } = [];
  protected IList<IModule> FailedModules { get; } = [];
  protected IList<IModule> LoadedModules { get; } = [];
  protected ILogger Logger { get; } = logger;
  protected IList<IModule> ScannedModules { get; } = [];
  protected IList<IPlugin> ScannedPlugins { get; } = [];
  ```
- Static config helpers:
  ```csharp
  public static bool ConfigureDevConfig(string assemblyQualifiedName, IConfigStore devConfigStore,
      IElementConfig componentConfig, EventHandler<ConfigUpdatedEventArgs>? devConfigUpdated = null);
  public static bool ConfigureUserSettings(string assemblyQualifiedName, IConfigStore userSettingsStore,
      IElementConfig componentConfig, EventHandler<ConfigUpdatedEventArgs>? userSettingsUpdated = null,
      ILogger? logger = null);
  ```
  Both lower-case the first char of the AQN to build the store key; match existing keys by splitting on `,` and comparing assembly name invariant-culture. `ConfigureUserSettings` logs error (or `Console.WriteLine`) when config has no schema and is not `EmptyJsonConfig`.
- Context methods:
  ```csharp
  public IDictionary<string, string> GetDevConfigSchemaList();
  public TConcreteType? GetModule<TConcreteType>() where TConcreteType : class, IModule;
      // ServiceProvider.GetServices<IModule>().FirstOrDefault(m => typeof(TConcreteType).IsAssignableFrom(m.GetType()))
  public TConcreteType? GetPlugin<TConcreteType>() where TConcreteType : class, IPlugin;
      // ServiceProvider.GetServices<IPlugin>().FirstOrDefault(p => typeof(TConcreteType).IsAssignableFrom(p.GetType()))
  public IDictionary<string, string> GetUserSettingsSchemaList();
  ```
- **Init lifecycle — `sealed override Task InitAsync`**:
  1. `TryBeginInit()` — if `IsInitialized || initializationStarted`, calls `OnAlreadyInitialized()` and awaits `WaitForInitializationAsync(ct)`. Else sets `initializationStarted = true`, logs, then `((List<IModule>)this.ScannedModules).AddRange(this.ServiceProvider.GetServices<IModule>())`, and `((List<IPlugin>)this.ScannedPlugins).AddRange(this.ServiceProvider.GetServices<IPlugin>())`.
  2. `TryHandleHelpRequest()` — if `--h/--help` present (`ShouldShowHelp()`), `PrintHelp()` then `initializationTcs.TrySetResult()` and returns.
  3. `RunInitPipelineAsync(ct)`:
     ```csharp
     await OnBeforeInitAsync(ct);
     this.InitCommandLineOptions();          // foreach ScannedModules: module.CommandLineOptions.Parse(args)
     await InitConfigAsync();                // -> InitDevConfigAsync then InitUserSettingsAsync
     await InitModulesAsync(ct);
     await OnInitAsync(ct);
     this.CompleteInitialization();
     ```
     On exception: logs, `initializationTcs.TrySetException(e)`, rethrows. `finally` block also calls `initializationTcs.TrySetResult()`.
- **Shutdown lifecycle — `sealed override Task ShutdownAsync`**: foreach `LoadedModules.ToList()`: `await module.ShutdownAsync(ct)` (on exception, add to `FailedModules` and log), then `await OnShutdownAsync(ct)`.
- `WaitForInitializationAsync`: `return cancellationToken.CanBeCanceled ? this.initializationTcs.Task.WaitAsync(cancellationToken) : this.initializationTcs.Task;`
- Overridable hooks:
  ```csharp
  public virtual Task NotifyAsync(string message, NotificationType notificationType);   // delegates to 3-arg
  public virtual Task NotifyAsync(string message, NotificationType notificationType, int duration);
      // switch on type -> Logger.LogError/LogInformation/LogWarning; returns Task.CompletedTask
  protected virtual bool CheckModuleForConflicts(IModule module) => false;
  protected override Task OnInitAsync(CancellationToken = default) => Task.CompletedTask;
  protected override Task OnShutdownAsync(CancellationToken = default) => Task.CompletedTask;
  protected virtual async Task InitModuleAsync(IModule module, CancellationToken = default);
      // module.InitAsync(ct); LoadedModules.Add(module)
  ```
- Protected async helpers:
  ```csharp
  protected async Task InitConfigAsync();          // throws InvalidOperationException if Dev==UserSettings filename
  protected void InitCommandLineOptions();
  protected async Task InitDevConfigAsync();       // creates folder/file, reads/deserializes ConfigStore, ConfigureDevConfig for self+modules+plugins, UpdateConfigFileAsync
  protected async Task InitUserSettingsAsync();    // mirror of InitDev for user settings
  protected void InitModules();                    // InitModulesAsync(CancellationToken.None).GetAwaiter().GetResult()
  protected async Task InitModulesAsync(CancellationToken); // foreach ScannedModules: CheckModuleForConflicts -> skip to ConflictedModules ; else InitModuleAsync (errors -> FailedModules)
  protected async Task UpdateConfigFileAsync(string fileName, IConfigStore configStore); // serializes indent+JsonSettings.SerializerSettings; catches UnauthorizedAccess/Argument/PathTooLong/DirectoryNotFound/NotSupported/JsonSerialization
  ```
- Config-update fan-out (wireup): `DevConfig_ConfigUpdated` / `UserSettings_ConfigUpdated` each: iterate `(store.UpdatedEvent?.GetInvocationList() ?? [])`, `Task.Run(() => { subscriber.Invoke(this, new ConfigStoreUpdatedEventArgs(store)); })`, catch+log+**rethrow**; then `_ = UpdateConfigFileAsync(...)` fire-and-forget. These are assigned as handlers during `ConfigureDevConfig`/`ConfigureUserSettings` calls in `InitDevConfigAsync`/`InitUserSettingsAsync`.
- Config file paths come from `Constants.ApplicationDevConfigFileName` / `Constants.ApplicationUserSettingsFileName` inside `Constants.ConfigFolderPath`.

### 2.11 Default-config / app plumbing

**`DefaultConfiguration` — `DependencyInjection/DefaultConfiguration.cs`** (details in §3).

---

## 3. DI & assembly loading

### 3.1 Registration entry — `GenericService<TApplication>.ConfigureBaseServices` — `GenericService\`1.cs`

```csharp
protected void ConfigureBaseServices(IServiceCollection services)
{
    try {
        if (this.applicationStartupConfig is not null)
            services.AddSingleton(this.applicationStartupConfig);
        DefaultConfiguration.AddApplication<TApplication>(services);
        DefaultConfiguration.AddConsoleHelp(services);
        DefaultConfiguration.AddModulesAndPlugins(services);
        this.AddLogging(services);
    }
    catch (Exception e) {
        // logs, handles ReflectionTypeLoadException.LoaderExceptions, "Press any key to exit..." + Console.ReadKey(); throw
    }
}
```

### 3.2 `DefaultConfiguration` static methods — `DependencyInjection/DefaultConfiguration.cs`

```csharp
public static void AddApplication<TApplication>(IServiceCollection services)
    where TApplication : class, IApplication, IApplicationContext
{
    services.AddSingleton<TApplication>();
    services.AddSingleton<IApplication>(x => x.GetRequiredService<TApplication>());
    services.AddSingleton<IApplicationContext>(x => x.GetRequiredService<TApplication>());
}

public static void AddConsoleHelp(IServiceCollection services)
    => services.AddSingleton<IOptionsProvider, BaseApplicationOptions>();

public static void AddLogging(IServiceCollection services)
{
    services.AddLogging(logging => {
        logging.ClearProviders();
        logging.AddFilter("*", LogLevel.Trace);
        if (LightFrameLogging.Configure is null) logging.AddSimpleConsole(o => { o.SingleLine=true; o.TimestampFormat="HH:mm:ss "; });
        else LightFrameLogging.Configure(logging);
    });
}

public static void AddModulesAndPlugins(IServiceCollection services)
```

### 3.3 Module/plugin/component discovery & registration — `DefaultConfiguration.AddModulesAndPlugins`

Scan order:
1. **Base directory** `AppContext.BaseDirectory`: `ScanRegistrations<IModule>`, `<IPlugin>`, then `<IComponent>`.
2. **`Constants.ModulesFolderPath`**: if dir missing, returns. Else `ScanRegistrations<IModule>` and `<IComponent>`. Then if `Constants.PluginsFolderPath` missing, returns; else `ScanRegistrations<IPlugin>`.
3. **Per-module folders**: `Directory.GetDirectories(Constants.ModulesFolderPath)` (i.e. `Modules/{module_name}`):
   - `ScanRegistrations<IModule>`, `<IComponent>` on the module folder.
   - For each subfolder except `Constants.DependenciesFolderName` (`Modules/{module_name}/{plugin_name}`): `ScanRegistrations<IPlugin>`.
   - Comment in source notes dependencies live at `Modules/{module_name}/Dependencies` and `Modules/{module_name}/{plugin_name}/Dependencies`.

`private static void ScanRegistrations<TType>(IServiceCollection services, string folder)`:
- Bails if folder doesn't exist.
- `foreach (var dll in Directory.GetFiles(folder, "*.dll"))`: `Assembly.LoadFrom(dll)`; for each `type` where `assembly.GetTypes()` has `typeof(TType).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract` → `services.AddSingleton(typeof(TType), type)`. Outer try/catch swallows (`catch` → "ignore bad assemblies"; `catch (ArgumentException)` → no-op).

**Pattern confirmed:** module/plugin/component registration uses **`Assembly.LoadFrom` + `assembly.GetTypes()` reflection scanning** (NOT `MetadataLoadContext`). Types are registered as **singletons** keyed by `IModule`/`IPlugin`/`IComponent` service type. Discovered instances are then obtained by `GetServices<IModule>()` / `GetServices<IPlugin>()` / `GetServices<IComponent>()` inside `BaseApplication.TryBeginInit` and `LoadAllComponents`/`LoadAllPlugins`.

### 3.4 `AppDomain.CurrentDomain.AssemblyResolve` — where it is hooked

- **`ServiceFactory.RunAsync<TService>`** (`ServiceFactory.cs`): `AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(AssemblyResolver.ComponentResolver);` right after `Constants.Initialize(...)`.
- **`Topshelf.ServiceFactory.Run<TService>`** (`Xpleria.LightFrame.Topshelf/ServiceFactory.cs`): same assignment after `Constants.Initialize(...)`.
- **`CloudService.RunAsync<TService,TCloudApplication>`** (`Xpleria.LightFrame.Cloud/CloudService.cs`): same assignment near top.

### 3.5 `AssemblyResolver` — `Reflection/AssemblyResolver.cs` (the resolve handler)

- `public static Assembly? ComponentResolver(object? sender, ResolveEventArgs args)`:
  - bails on null `args`/`args.Name`.
  - `packageName = args.Name.Split(',')[0]`; `fileName = packageName + ".dll"`.
  - recursive `GetFiles(AppContext.BaseDirectory)`; first file ending with `{Path.DirectorySeparatorChar}{fileName}` → `Assembly.LoadFile(file)`.
  - then exact `AppContext.BaseDirectory/fileName` → `Assembly.LoadFile`.
  - else `Constants.ModulesFolderPath/fileName` → LoadFile.
  - else `Constants.ModulesFolderPath/Constants.DependenciesFolderName/fileName` → LoadFile.
  - else if `!fileName.StartsWith("System", ...)`: try `Directory.GetFiles(Constants.ModulesFolderPath, fileName, SearchOption.AllDirectories)`, match by `AssemblyName.GetAssemblyName(file).Name == packageName` → LoadFile.
    - `#if DEBUG`: also probes `~/.nuget/packages/{packageName}`, copies matching full-name dll into `ModulesFolderPath/DependenciesFolderName` and LoadFile. (Compiled out in Release.)
  - else logs "assembly not found" and returns null.
- `public static IEnumerable<string> GetFiles(string path)` — BFS directory walk with per-dir try/catch writing to `Console.Error`.
- Loads all resolved assemblies with **`Assembly.LoadFile`**.
- Source TODOs: "Recursive scan in all sub folders"; "Make platform independent".

### 3.6 Binder / constants initialization

- `ServiceFactory.RunApplication<TApplication>` / `RunApplicationAsync<TApplication>` delegate to the generic service overloads with `GenericService<TApplication>`. The generic service initializes the application configuration through `DefaultConfiguration.BuildConfiguration()`.
- `ServiceFactory.Run<TService>` delegates to `TService.StartAsync(...)`; `GenericService<TApplication>.ConfigureBaseServices` registers `BaseApplicationOptions` through `DefaultConfiguration.AddConsoleHelp`.
- `Topshelf.ServiceFactory.Run<TService>` wires `services.AddSingleton<IOptionsProvider, TopshelfOptions>()`. `RunApplication<TApplication>` / `RunApplicationAsync<TApplication>` delegate to the `TService` overload with `GenericService<TApplication>`.

---

## 4. Service hosting

### 4.1 `ServiceFactory` (core, non-Topshelf) — `ServiceFactory.cs`

Static class, namespace `Xpleria.LightFrame`. "A static class used to run an application as a Service without Topshelf."

Methods (exact signatures):
```csharp
public static void Run<TService>(IServiceInfo? serviceInfo = null,
    Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null,
    HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production,
    bool singleInstanceProcess = true)
    where TService : class, IService, new()
    => RunAsync<TService>(...).GetAwaiter().GetResult();

public static async Task RunAsync<TService>(IServiceInfo? serviceInfo = null,
    Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null,
    HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production,
    bool singleInstanceProcess = true)
    where TService : class, IService, new()
```
`RunAsync<TService>` body:
1. `Constants.Initialize(ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs()));`
2. hook `AppDomain.CurrentDomain.AssemblyResolve` → `AssemblyResolver.ComponentResolver`.
3. `new ServiceStartupCoordinator()` → `startup.EnsureSingleInstance(singleInstanceProcess)`; if false, return (has already done Console.ReadKey wait).
4. `serviceInfo ??= ServiceInfo.Default();`
5. `var service = new TService();`
6. `new ServiceSignalRegistrar()` → `signals.Register(service);`
7. local `ConfigureServices`: `services.AddSingleton<IOptionsProvider, BaseApplicationOptions>(); configureServices?.Invoke(services);`
8. try: `var started = await service.StartAsync(serviceInfo, hostingEnvironment, ConfigureServices, onServiceProviderCreated);` if !started return; `await service.WaitForInitializationAsync();` `await lifecycle.WaitForStopAsync(service);`
9. finally: `signals.Unregister();`

Additional application-specific entry points:
```csharp
public static void RunApplication<TApplication>(...IServiceInfo? ..., HostingEnvironmentType = Production, bool singleInstanceProcess = true)
    where TApplication : BaseApplication, new()
    => Run<GenericService<TApplication>>(...);
public static Task RunApplicationAsync<TApplication>(...) => RunAsync<GenericService<TApplication>>(...);
public static void RunConsoleApplication(...) => Run<ApplicationService>(...);
public static Task RunConsoleApplicationAsync(...) => RunAsync<ApplicationService>(...);
```
The former `TApplicationDevConfig` type parameter was unused. These uniquely named methods avoid colliding with `Run<TService>` / `RunAsync<TService>` while retaining the application-specific `GenericService<TApplication>` convenience. The two-type-parameter signatures were renamed before a stable release; source callers should use `RunApplication<TApplication>` / `RunApplicationAsync<TApplication>`. No package has been published.

### 4.2 `ServiceStartupCoordinator` (single-instance) — `ServiceHosting/ServiceStartupCoordinator.cs`

`internal sealed class ServiceStartupCoordinator`. Single method:
```csharp
public bool EnsureSingleInstance(bool singleInstanceProcess)
{
    if (!singleInstanceProcess) return true;
    var current = Process.GetCurrentProcess().ProcessName;
    if (Process.GetProcessesByName(current).Length > 1)
    {
        this.logger.LogError("Instance already running! Cannot start Application");
        this.logger.LogError("Press any key to exit...");
        Console.ReadKey();
        return false;
    }
    return true;
}
```
- **Pattern confirmed:** single-instance enforcement is **process-name counting** (`Process.GetProcessesByName(...).Length > 1`), **not** a named mutex. Logging via `LogFactory.GetLogger(typeof(ServiceStartupCoordinator).FullName ?? ...)` in ctor.

### 4.3 `ServiceSignalRegistrar` — `ServiceHosting/ServiceSignalRegistrar.cs`

`internal sealed class`. Lock field: `Lock` on `NET9_0_OR_GREATER`, else `object stopLock`. Handles: `Console.CancelKeyPress`, `AppDomain.CurrentDomain.ProcessExit`, `AssemblyLoadContext.Default.Unloading`.
- `public void Register(IService service)` — idempotent (`if (this.isRegistered) return;`). Registers:
  - `cancelHandler`: sets `e.Cancel = true`, then `StopOnceAsync().GetAwaiter().GetResult()`.
  - `processExitHandler`: `StopOnceAsync()...GetResult()`.
  - `unloadingEventHandler`: `_ = StopOnceAsync().ContinueWith(task => log, OnlyOnFaulted, TaskScheduler.Default)`.
  - subscribes `Console.CancelKeyPress`, `AppDomain.CurrentDomain.ProcessExit`; tries `AssemblyLoadContext.Default.Unloading` (catch logs).
- `public void Unregister()` — idempotent; unsubscribes all three; resets `isRegistered`, `service`, `stopTask=null`.
- `private Task StopOnceAsync()` — lock; if not registered or service null → `Task.CompletedTask`; else `return this.stopTask ??= this.service.StopAsync();` (**stop runs at most once**; subsequent fall to the same task).
- Note: the process-exit handler also does an `AssemblyLoadContext.Default` reference via `System.Runtime.Loader`.

### 4.4 `ServiceLifecycleRunner` — `ServiceHosting/ServiceLifecycleRunner.cs`

`internal sealed class`. Single method:
```csharp
public Task WaitForStopAsync(IService service) => this.WaitForStopTask(service);
private Task WaitForStopTask(IService service)
{
    var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    void Handler(object? s, EventArgs e) { service.Stopped -= Handler; stopped.TrySetResult(); }
    service.Stopped += Handler;
    return stopped.Task;
}
```

### 4.5 `GenericService<TApplication>` — `GenericService\`1.cs`

`public class GenericService<TApplication> : IService<TApplication>, IDisposable where TApplication : class, IApplication, IApplicationContext`.

Fields: `initializationTcs` (`RunContinuationsAsynchronously`), `serviceProvider`, `applicationStartupConfig`, `cancellationTokenSource`.
- Ctor: `this.Logger = LogFactory.GetLogger<GenericService<TApplication>>();`.
- Members:
  ```csharp
  public event EventHandler<EventArgs>? Started;
  public event EventHandler<EventArgs>? Stopped;
  public TApplication? Application { get; set; }
  public IServiceInfo? ServiceInfo { get; protected set; }
  protected ILogger Logger { get; }
  public virtual async Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType,
      Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null,
      CancellationToken cancellationToken = default);
  public virtual async Task<bool> StopAsync(CancellationToken cancellationToken = default);
  public async Task WaitForInitializationAsync(CancellationToken cancellationToken = default);
  protected virtual void AddLogging(IServiceCollection services) => DefaultConfiguration.AddLogging(services);
  protected virtual void Dispose(bool disposing);
  protected virtual async Task<IServiceProvider> InitApplicationAsync(IApplicationStartupConfig applicationStartupConfig,
      Action<IServiceCollection>? configureServices = null);
  protected void ConfigureBaseServices(IServiceCollection services);
  private async Task InitMethodAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironment,
      Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null);
  ```
- `StartAsync` flow: `ServiceInfo = serviceInfo`; `await InitMethodAsync(...)`; fire each `Started` subscriber on `Task.Run`; `await WaitForInitializationAsync(cancellationToken)`; return `true`.
- `StopAsync`: if `cts?.IsCancellationRequested == true` return true; cancel cts; fire each `Stopped` subscriber on `Task.Run`; if `Application` not null `await Application.ShutdownAsync(ct)`; return true. catch: `Console.WriteLine(e.Message); throw;`.
- `WaitForInitializationAsync`: `await this.initializationTcs.Task.WaitAsync(ct);` then if `Application` not null `await Application.WaitForInitializationAsync(ct)`.
- `InitApplicationAsync`: builds `ServiceCollection`, local `ConfigureServices` (= `ConfigureBaseServices` + caller's `configureServices`), `provider = services.BuildServiceProvider()`, `this.Application = provider.GetRequiredService<TApplication>()`, `await this.Application.InitAsync()`, return provider.
- `InitMethodAsync`: `ThreadPool.SetMinThreads(25, minIOC)` (trace-logged); create cts; `this.applicationStartupConfig = new ApplicationStartupConfig(hostingEnvironment, serviceInfo, this.cancellationTokenSource.Token)`; `this.serviceProvider = await InitApplicationAsync(...)`; `onServiceProviderCreated?.Invoke(serviceProvider)`; on exception log + `initializationTcs.TrySetException(e)` + throw; `finally { initializationTcs.TrySetResult(); }`.
- `ConfigureBaseServices` listed in §3.1.
- `Dispose(bool)` disposes `serviceProvider` and `cancellationTokenSource`.

### 4.6 `ApplicationService` — `ApplicationService.cs`

```csharp
public class ApplicationService : GenericService<ConsoleApplication>, IService<ConsoleApplication>, IDisposable { }
```
- Empty sealed-of-components class: the console-application service default.

### 4.7 Supporting service types — `Service/`

**`ServiceInfo` — `Service/ServiceInfo.cs`** (implements `IServiceInfo`):
- parameterless ctor sets `Description`/`DisplayName`/`Name` all to `Process.GetCurrentProcess().ProcessName`.
- ctor `(string description, string displayName, string name)`.
- `public static ServiceInfo Default() => new();`

**`ApplicationStartupConfig` — `Service/ApplicationStartupConfig.cs`** (implements `IApplicationStartupConfig`):
- primary ctor `(HostingEnvironmentType hostingEnvironment, IServiceInfo serviceInfo, CancellationToken cancellationToken)`; exposes `CancellationToken`, `HostingEnvironment`, `ServiceInfo { get; set; }`.

**`IApplicationStartupConfig` / `IService` / `IService<TApplication>` / `IServiceInfo`** — abstractions covered in §1.11.

---

## 5. Web / SelfHost / Cloud / NLog

### 5.1 `WebApplication : BaseApplication` — `Web/WebApplication.cs`

- Primary ctor `(IServiceProvider serviceProvider, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger)`.
- Members:
  ```csharp
  protected IHubContext<NotificationHub> NotificationHubContext =>
      this.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();
  public override async Task NotifyAsync(string message, NotificationType notificationType);
      // -> SendNotificationAsync(message, notificationType)
  public override async Task NotifyAsync(string message, NotificationType notificationType, int duration);
      // -> SendNotificationAsync(message, notificationType, duration)
  protected override bool CheckModuleForConflicts(IModule module);
  private async Task SendNotificationAsync(string message, NotificationType type, int? duration = null);
  ```
- `CheckModuleForConflicts`: if module is `ISelfHostModule`, conflicts when its `SelfHostSettings?.Url` equals the URL of an already-loaded `ISelfHostModule`; adds to `ConflictedModules` and logs; returns conflict || `base.CheckModuleForConflicts(module)`.
- `SendNotificationAsync`: `this.NotificationHubContext.Clients.All.SendAsync("Notify", message, type.ToString()[, duration])`; catches, logs "Please check if framework hubs were added to the service collection".

**State-model note under the task's heading:** the "active/inactive" wording does not exist in this file — state is expressed via the base `BaseApplication` initialization/`IsInitialized` pipeline and the `initializationTcs` wait (see §2.10). No `Active`/`Inactive` enum or flag exists in `WebApplication`/`BaseApplication`; the closest state signal is `IsInitialized` (protected) and `WaitForInitializationAsync`.

### 5.2 `WebModule<TComponent,TPlugin> : BaseModule<TComponent,TPlugin>, IWebModule` — `Web/WebModule\`2.cs`

- Constraints `TComponent : class, IComponent`, `TPlugin : IPlugin`.
- Two ctors: `(string moduleName, IServiceProvider, ILogger<...>)` (builds `WebSettings` via `new WebSettings(this.GetType().Assembly, this.GetType().Namespace + ".WebRoot")`) and `(string moduleName, string moduleWebPath, IServiceProvider, ILogger<...>)` (builds `WebSettings { WebPath = moduleWebPath, WebRootNamespace = this.GetType().Namespace + ".WebRoot" }`).
- Members:
  ```csharp
  public IWebSettings WebSettings { get; set; }
  protected override void AddLogging(IServiceCollection services) => DefaultWebConfiguration.AddLogging(services);
  protected void ConfigureAppInternal(IApplicationBuilder app);
      // ServiceProvider = app.ApplicationServices; UseCors(name) if CorsPolicy; UseDefaultFiles; UseStaticFiles(EmbeddedFileProvider(WebRootAssembly, WebRootNamespace), RequestPath=GetBaseHref());
      // per IWebPlugin: static files via its WebSettings; physical "WebRoot" dir under AppContext.BaseDirectory if exists;
      // UseRouting; UseEndpoints: MapDefaultControllerRoute; per plugin: MapGet(GetBaseHref) SPA index, signalR/mvc mappings; own signalR/mvc mappings; SPA index MapGet + MapFallback; this.Configure(app)
  protected void ConfigureServicesInternal(IServiceCollection services);
      // AddControllersWithViews().AddApplicationPart(WebRootAssembly); AddRouting; ConfigureBaseServices; AddCors(policy); DefaultWebConfiguration.ConfigureWebServices(services, WebRootAssembly, HostingEnvironment==Development); ConfigureServices(services)
  protected virtual void Configure(IApplicationBuilder app) { }           // web-host override point
  protected override void ConfigurePlugin(IServiceCollection services, TPlugin plugin);
      // if IWebPlugin: webPlugin.WebSettings.ModuleWebPath = this.WebSettings.WebPath; if WebRootAssembly != null -> AddControllersWithViews().AddApplicationPart(...)
  protected override void ConfigureModule() => this.ConfigureSettings(this.WebSettings);
  protected virtual void ConfigureSettings(IWebSettings webSettings) { }
  protected override IEnumerable<TPlugin> IsPluginConflicted(TPlugin plugin);
      // conflicts when equal WebPath among loaded IWebPlugins (throws no error; logs Error)
  ```

### 5.3 `WebPlugin : ConsolePlugin, IWebPlugin` — `Web/WebPlugin.cs`

- Ctor `(string pluginName, IServiceProvider, ILogger<WebPlugin>)`; builds `WebSettings = new PluginWebSettings { WebPath = pluginName.ToUrlFriendly(), WebRootNamespace = this.GetType().Namespace + ".WebRoot" }`.
- `public IPluginWebSettings WebSettings { get; }`.

### 5.4 `WebService : GenericService<WebApplication>` — `Web/WebService.cs`

```csharp
public class WebService : GenericService<WebApplication>, IService<WebApplication>, IDisposable
{
    protected override void AddLogging(IServiceCollection services) => DefaultWebConfiguration.AddLogging(services);
}
```

### 5.5 SignalR hubs — `Web/SignalR/Hubs/`

- **`LogHub(ILogger<LogHub> logger) : Hub`** — methods `LogCritical(string)`, `LogDebug(string)`, `LogError(string)`, `LogInformation(string)`, `LogTrace(string)`, `LogWarning(string)`, each calling the injected `ILogger` with `"{message}"` template. For frontend logging.
- **`NotificationHub() : Hub`** — empty; used to send notifications to the UI (the actual `Notify` message is pushed by `WebApplication.SendNotificationAsync`).
- **`SettingsHub(IApplicationContext applicationContext, ILogger<SettingsHub> logger) : Hub`**:
  ```csharp
  public async override Task OnConnectedAsync();   // Clients.Caller.SendAsync("SettingsUpdated", applicationContext.UserSettingsStore); base
  public IDictionary<string, string> GetSchemaList() => this.applicationContext.GetUserSettingsSchemaList();
  public void UpdateSettings(string userSettingsFullyQualifiedName, string settingsString);
      // if store key exists: store.List[key].UpdateConfig(settingsString); LogInformation("Settings Updated"); else LogError("Settings key not found: {..}")
  ```

### 5.6 Hub wiring — `Web/Extensions/EndpointExtensions.cs`

```csharp
public static void AddFrameworkHubs(this IEndpointRouteBuilder endpoints, string baseHref = "")
{
    endpoints.MapHub<LogHub>("framework/log-hub".GetAbsolutePath(baseHref));
    endpoints.MapHub<NotificationHub>("framework/notification-hub".GetAbsolutePath(baseHref));
    endpoints.MapHub<SettingsHub>("framework/settings-hub".GetAbsolutePath(baseHref));
}
```
- Path format `/ [base-href] / framework / [hub-name]-hub`.

### 5.7 `SignalRMapping<THub> : ISignalRMapping` — `Web/SignalR/SignalRMapping\`1.cs`

- Ctor `(string path, Action<HttpConnectionDispatcherOptions> configureOptions)` and `(string path)`.
- `public void Map(IEndpointRouteBuilder endpoints)` → `endpoints.MapHub<THub>(this.Path[, this.ConfigureOptions])`; throws `ArgumentNullException` if endpoints null.

### 5.8 Web settings types

**`WebSettings : IWebSettings`** — `Web/Settings/WebSettings.cs`:
- ctor `()` sets `WebRootAssembly = this.GetType().Assembly` and initializes the base `WebRootNamespace` backing state from `this.GetType().Namespace ?? ""` without virtual setter dispatch; ctor `(Assembly webRootAssembly, string webRootNamespace)` stores the assembly and initializes the backing state from the supplied namespace the same way.
- props: `bool ConfigureSpaIndex {get;set;} = true; ICorsPolicy? CorsPolicy {get;set;} string WebPath {get;set;} = ""; Assembly WebRootAssembly {get;set;} virtual string WebRootNamespace {get;set;}`; the virtual property remains available to subclasses and later callers.
- protected lists `MvcRouteMappingList` / `SignalRMappingsList`.
- methods: `AddMvcRouteMapping(string routeName, string controller, string action, string routePattern)` (prepends `GetBaseHref()` via `GetAbsolutePath`); `AddSignalRMapping<THub>(string relativePath)` and `(string relativePath, Action<HttpConnectionDispatcherOptions>)`; `ClearMvcRouteMappings()`; `ClearSignalRMappings()`; `virtual string GetBaseHref() => this.WebPath;` `IList<IMvcRouteMapping> GetMvcRouteMappings()`; `IList<ISignalRMapping> GetSignalRMappings()`.

**`PluginWebSettings : WebSettings, IPluginWebSettings`** — `Web/Settings/PluginWebSettings.cs`: adds `public string ModuleWebPath {get;set;} = "";` (base HREF becomes `/module-web-path/plugins/plugin-web-path`).

**`CorsPolicy(string name, Action<CorsPolicyBuilder> policyBuilder) : ICorsPolicy`** — `Web/Cors/CorsPolicy.cs`: props `Name`, `PolicyBuilder`.

**`MvcRouteMapping : IMvcRouteMapping`** — `Web/Mvc/MvcRouteMapping.cs`: four ctors (name/defaults/template, ±constraints; controller/action variant builds `Defaults = new { controller, action }`); `void Map(IRouteBuilder)` → `MapRoute(...)`; `void Map(IEndpointRouteBuilder)` → `MapControllerRoute(...)`.

### 5.9 Web DI — `Web/DependencyInjection/DefaultWebConfiguration.cs`

```csharp
public static void ConfigureWebServices(IServiceCollection services, Assembly? assembly = null, bool enableDebugging = false)
{
    services.AddSignalR(hubOptions => hubOptions.EnableDetailedErrors = enableDebugging)
            .AddNewtonsoftJsonProtocol(options => {
                options.PayloadSerializerSettings.Converters.Add(new StringEnumConverter());
                options.PayloadSerializerSettings.NullValueHandling = NullValueHandling.Ignore;
                options.PayloadSerializerSettings.DateTimeZoneHandling = DateTimeZoneHandling.Utc;
            });
    var mvcBuilder = services.AddControllersWithViews();
    if (assembly != null) mvcBuilder.AddApplicationPart(assembly);
}
public static void AddLogging(IServiceCollection services) => DefaultConfiguration.AddLogging(services);
```

**`HttpContextExtensions`** — `Web/Extensions/HttpContextExtensions.cs`: `ReturnIndexFile(this HttpContext context, Assembly assembly, string webRootNamespace)` — reads embedded `index.html` via `EmbeddedFileProvider`, writes to response; throws `FileNotFoundException` if `NotFoundFileInfo`.

### 5.10 SelfHost — `src/Xpleria.LightFrame.SelfHost/`

**`SelfHostApplication : Web.WebApplication, ISelfHostApplication`** — `SelfHostApplication.cs`:
- ctor `(IApplicationStartupConfig, ILogger<SelfHostApplication>)`; the `SelfHostSettings` auto-property initializes to `new SelfHostSettings(new Uri("http://127.0.0.1:7230"))`; the constructor does not dispatch to virtual setters or invoke `ConfigureSettings`.
- props: `public virtual IWebSettings? WebSettings {get; protected set;}`, `public virtual ISelfHostSettings? SelfHostSettings {get; protected set;}`.
- `public void ConfigureApp(Microsoft.AspNetCore.Builder.WebApplication app)` — if settings are non-null, invokes `ConfigureSettings(SelfHostSettings)` once at entry, after derived construction and before pipeline setup; then throws if WebSettings/SelfHostSettings are null. Configures embedded static files (own assembly + WebRootNamespace, at `GetBaseHref()`), calls `UseRouting`, maps SignalR and MVC mappings, maps the fallback to `ReturnIndexFile(...)`, and when `Url != null && EnableFrameworkHubs` calls `app.AddFrameworkHubs(GetBaseHref())`; if `LaunchBrowser`, calls `Browser.Launch(Url, CancellationToken, BrowserTitle)`; finally `this.Configure(app)`.
- hooks `protected virtual void Configure(IApplicationBuilder app)` and `protected virtual void ConfigureSettings(ISelfHostSettings selfHostSettings)`; the settings hook runs once from `ConfigureApp`, after derived construction and before pipeline configuration.

**`SelfHostModule<TComponent,TPlugin> : WebModule<...>, ISelfHostModule`** — `SelfHostModule\`2.cs`:
- ctor registers `this.ApplicationContext.CancellationToken.Register(() => this.webHostStartedTcs.TrySetResult());`.
- `public ISelfHostSettings SelfHostSettings { get; set; } = new SelfHostSettings(new Uri("http://localhost:8400"));`; `protected IHost? Host { get; private set; }`.
- `ConfigureModule()` = base + `ConfigureSelfHostSettings(this.SelfHostSettings)`.
- `protected override async Task OnStartHostAsync` — if `Url == null` log error/return; trace "Starting Web Host ... at {url}"; `this.Host = SelfHost.RunAsync(Url, ApplicationContext, ConfigureServicesInternal, ConfigureApp, ConfigureKestrel, ConfigureHost)`; `await webHostStartedTcs.Task.WaitAsync(ct)`; if `LaunchBrowser`, build `UriBuilder` (host → `localhost` when `Host == "any"`), `Browser.Launch(...)`.
- hooks `ConfigureHost(IWebHostBuilder)`, `ConfigureKestrel(KestrelServerOptions)`, `ConfigureSelfHostSettings(ISelfHostSettings)`.
- `ApplicationContext_UserSettingsStoreUpdated`: pushes `Clients.All.SendAsync("SettingsUpdated", UserSettingsStore)` via `IHubContext<SettingsHub>`.
- `ConfigureApp(IApplicationBuilder app)` (private): `ConfigureAppInternal(app)`; `webHostStartedTcs.TrySetResult()`; `app.UseEndpoints(... { if Url != null && EnableFrameworkHubs { endpoints.AddFrameworkHubs(GetBaseHref()); UserSettingsStoreUpdated += ApplicationContext_UserSettingsStoreUpdated; } })`.

**`SelfHostService : GenericSelfHostService<SelfHostApplication, SelfHostDevConfig>`** — `SelfHostService.cs`. Empty class.

**`GenericSelfHostService<TApplication, TSelfHostDevConfig> : GenericService<TApplication>`** — `GenericSelfHostService\`2.cs`:
- constraints `TApplication : class, ISelfHostApplication, IApplicationContext`, `TSelfHostDevConfig : SelfHostDevConfig, new()`.
- `ServiceHost` and `HostStarted` are inherited from `GenericService<TApplication>`; developer config remains a local value returned by `LoadDevConfig`.
- `protected virtual void Configure(WebApp app)` — resolves the application from `app.Services`, binds `BaseApplication` to that provider, calls `ConfigureApp(app)`, then explicitly discards the `InitAsync()` task.
- `protected virtual void ConfigureServices(IServiceCollection services)` — `DefaultWebConfiguration.ConfigureWebServices(services); this.ConfigureBaseServices(services);`.
- `Dispose(bool)` delegates to `GenericService<TApplication>` for host disposal.
- **`InitApplicationAsync` override**: builds configuration with `DefaultConfiguration.BuildConfiguration()`, derives the folder and dev-config paths through `new LightFramePaths(configuration)`, and loads a local config via `LoadDevConfig(configFilePath, configFolderPath)`. Load failures wait for a key only on interactive, non-redirected consoles, then throw `LightFrameHostStartException` with file/type/directory context. Validation: missing IP or `Port == 0` → `InvalidOperationException`; unparsable IP → `FormatException`; port outside 1..65535 → `InvalidOperationException`. Forms `http://{IpAddress}:{Port}`, assigns the host to inherited `ServiceHost`, sets `HostStarted`, resolves and binds the application, then returns inherited `ServiceHost.Services` directly.

**`SelfHost` host builder — `Hosting/SelfHost.cs`** (static):
- `RunAsync<TStartup>(Uri url, HostingEnvironmentType, Action<KestrelServerOptions>? options = null, Action<IWebHostBuilder>? configureHost = null)` — `Host.CreateDefaultBuilder().ConfigureWebHostDefaults(CreateWebHostConfigurator<TStartup>(...)).UseEnvironment(hostingEnvironment.ToString())`; `.Build()`; `host.RunAsync()`; returns host. On `TargetInvocationException` with inner "Access is denied" logs netsh/urlacl guidance (`#if _WINDOWS`).
- `RunAsync(Uri url, HostingEnvironmentType, Action<IServiceCollection> configureServices, Action<WebApplication> configureApp, CancellationToken, Action<KestrelServerOptions>? options = null, Action<IWebHostBuilder>? configureHost = null)` — minimal hosting: creates a `WebApplicationBuilder` for the environment, applies the optional host configuration, URL/Kestrel options and logging-provider clearing, invokes `configureServices`, builds the app, invokes `configureApp`, starts `app.RunAsync(cancellationToken)` fire-and-forget, and returns the app as `IHost`.
- Overloads delegating `RunAsync(Uri url, IApplicationContext applicationContext, ...)` and `RunAsync(Uri url, IApplicationStartupConfig applicationStartupConfig, ...)`.
- The generic-Startup configurator applies optional host configuration, URL/Kestrel settings, logging-provider clearing, `.UseStartup<TStartup>()`, and the environment. The minimal-hosting overload uses `WebApplicationBuilder` directly as described above.

**`SelfHostSettings(Uri url) : ISelfHostSettings`** — `Settings/SelfHostSettings.cs`: `BrowserTitle = ""`, `EnableFrameworkHubs = true`, `LaunchBrowser = false`, `virtual Uri Url = url`.

**`SelfHostDevConfig : EmptyJsonConfig, ISelfHostDevConfig`** — `Config/SelfHostDevConfig.cs`: `IpAddress = "127.0.0.1"`, `Port = 7230`; three ctors incl. schema/embedded variants.

**`SelfHost.ServiceFactory`** — `ServiceFactory.cs`: `RunSelfHostApplication(...)` / `RunSelfHostApplicationAsync(...)`; each does `Constants.Initialize(ConstantsInitializer.CreateFromArgs(...))` then delegates to `LightFrame.ServiceFactory.Run<SelfHostService>(...)` / `RunAsync<SelfHostService>(...)`.

### 5.11 Cloud — `src/Xpleria.LightFrame.Cloud/`

**`CloudApplication : BaseApplication, ICloudApplication`** — `CloudApplication.cs`:
- `NotifyAsync` overrides return `Task.CompletedTask` (no-op).
- `public async Task WaitForShutdownAsync(ct)` — if `!IsInitialized` log error/return; find first loaded `ICloudModule`; `await cloudModule.WaitForShutdownAsync(ct)`.
- `OnInitAsync` — base + if no loaded `ICloudModule` log error "No cloud module was found. Application closing...".
- `CheckModuleForConflicts` — returns true (error-log) if module is `ISelfHostModule` ("Self-Host modules can not be loaded in a cloud application"); true if more than one `ICloudModule` loaded ("Only one cloud module can be loaded per application").

**`CloudModule<TComponent,TPlugin> : WebModule<...>, ICloudModule`** — `CloudModule\`2.cs`:
- ctor registers `ApplicationContext.CancellationToken.Register(() => webHostStartedTcs.TrySetResult())`.
- `protected IHost? Host { get; private set; }`.
- `public void ConfigureApp(IApplicationBuilder applicationBuilder)` — `ConfigureAppInternal(...)`; `webHostStartedTcs.TrySetResult()`.
- `public void WaitForShutdown()` — if Host null log/return; `webHostStartedTcs.Task.GetAwaiter().GetResult(); this.Host.WaitForShutdown();`.
- `public async Task WaitForShutdownAsync(ct)` — if Host null log/return; `await webHostStartedTcs.Task.WaitAsync(ct); await Host.WaitForShutdownAsync(ct)`.
- `protected override async Task OnStartHostAsync(ct)` — `this.Host = CloudHost.RunAsync(ApplicationContext, ConfigureServicesInternal, ConfigureApp); await webHostStartedTcs.Task.WaitAsync(ct)`.

**`CloudService`** (static) — `CloudService.cs`:
- `Run<TService,TCloudApplication>(...)` (blocking) and `RunAsync<TService,TCloudApplication>(...)`:
  - constraints `TService : class, IService<TCloudApplication>, new()`, `TCloudApplication : ICloudApplication`.
  - `RunAsync` body: `AppDomain.CurrentDomain.AssemblyResolve += ComponentResolver`; `var service = new TService();`; if `singleInstanceProcess && Process.GetProcessesByName(...).Length > 1` log error + `Console.ReadKey()` (note: does **not** return in Cloud — it only logs/wait; continues). `serviceInfo ??= ServiceInfo.Default()`; `await service.StartAsync(...)`; `await service.WaitForInitializationAsync()`; if `service.Application is null` return; `await service.Application.WaitForShutdownAsync()`.
- convenience `Run(...)` / `RunAsync(...)` using `GenericService<CloudApplication>, CloudApplication`.

**`CloudHost`** (static) — `Hosting/CloudHost.cs`:
- `RunAsync<TStartup>(HostingEnvironmentType)` — `Host.CreateDefaultBuilder().ConfigureWebHostDefaults(CreateWebHostConfigurator<TStartup>(...)).UseEnvironment(...)`; `.Build()`; `host.RunAsync()`.
- `RunAsync(HostingEnvironmentType, Action<IServiceCollection> configureServices, Action<WebApplication> configure, CancellationToken)`: minimal hosting via `WebApplication.CreateBuilder(...)`; invokes `configureServices`, builds the app, invokes `configure`, starts `app.RunAsync(cancellationToken)` fire-and-forget, and returns the app as `IHost`.
- overloads `RunAsync(IApplicationContext, ...)` and `RunAsync(IApplicationStartupConfig, ...)`.
- The generic-Startup overload uses `CreateWebHostConfigurator<TStartup>` to apply `.UseIIS()`, clear logging providers, call `.UseStartup<TStartup>()`, and set the environment; the minimal-hosting overload uses `WebApplication.CreateBuilder(...)` instead.
- Both `CloudHost.RunAsync` overloads call `ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs());` (result unused — but constants get applied via the global `Constants`? Note: `CreateFromArgs` only *loads*; `Constants.Initialize` is separate. Here the return is discarded.)

### 5.12 NLog — `src/Xpleria.LightFrame.NLog/`

**`LightFrameLoggingBuilderExtensions`** — `LightFrameLoggingBuilderExtensions.cs`:
```csharp
public static ILoggingBuilder AddLightFrameNLog(this ILoggingBuilder builder, bool debug = false)
{
    return builder.AddNLog(Path.Combine(AppContext.BaseDirectory,
        debug ? LoggingConstants.NLogDebugConfigFile : LoggingConstants.NLogConfigFile));
}
```

**`LoggingConstants`** — `LoggingConstants.cs` (`internal static class`):
```csharp
public static string NLogConfigFile { get; private set; } = "NLog.config";
public static string NLogDebugConfigFile { get; private set; } = "NLog.debug.config";
```

**`NLogConfig`** — `NLogConfig.cs` (static):
```csharp
public static LogFactory CreateDefault(bool debug = false)
{
    var nlogFilePath = Path.Combine(AppContext.BaseDirectory, LoggingConstants.NLogConfigFile);
    if (!File.Exists(nlogFilePath))
    {
        var fileName = typeof(NLogConfig).Namespace + "." + (debug ? NLogDebugConfigFile : NLogConfigFile);
        // reads embedded resource, copies to nlogFilePath; throws InvalidOperationException if the embedded resource is missing
    }
    return LogManager.Setup().LoadConfigurationFromFile(nlogFilePath).LogFactory;
}
```
- Integration with core logging: `LogFactory`/`DefaultConfiguration.AddLogging` consult the static hook `LightFrameLogging.Configure` (`Logging/LightFrameLogging.cs`) — setting it once to invoke NLog providers (e.g. via `AddLightFrameNLog`) is the documented bridge. `LightFrameLogging.Configure` is a `public static Action<ILoggingBuilder>? Configure { get; set; }`.

---

## 6. Config

### 6.1 Event args (exact members)

**`ConfigUpdatedEventArgs : EventArgs`** — `Abstractions/Config/ConfigUpdatedEventArgs.cs`:
- primary ctor `(IJsonConfig jsonConfig)`; member `public IJsonConfig JsonConfig { get; } = jsonConfig;`.

**`ConfigStoreUpdatedEventArgs : EventArgs`** — `Abstractions/Config/ConfigStoreUpdatedEventArgs.cs`:
- primary ctor `(IConfigStore configStore)`; member `public IConfigStore ConfigStore { get; } = configStore;`.

### 6.2 `JsonConfig : IJsonConfig` — `Config/JsonConfig.cs` (abstract)

- Ctors: `protected JsonConfig()`, `protected JsonConfig(string schemaFileName)` (embedded resource in own assembly), `protected JsonConfig(string schemaFileName, Assembly? assembly)` — reads the resource stream into the base schema backing state without virtual setter dispatch; throws `InvalidOperationException` if the resource is missing.
- Members:
  ```csharp
  public event EventHandler<ConfigUpdatedEventArgs>? ConfigUpdated;
  [JsonIgnore] public virtual string Schema { get; set; } // Defaults to empty; constructor resource loading writes the backing state directly.
  public static TJsonConfig GetJsonConfig<TJsonConfig>(string filePath) where TJsonConfig : JsonConfig, new();
  public virtual void ResetToDefaults() { }
  public virtual string Serialize() => JsonConvert.SerializeObject(this);
  public virtual IJsonConfig UpdateConfig(string updatedJsonConfig)
  ```
- `GetJsonConfig<TConfig>`: creates default instance; creates folder; if file absent returns a new instance; reads and deserializes the `ConfigStore`; exact assembly-qualified key takes precedence. On a miss, it matches the type-name part before the first comma using ordinal case-insensitive comparison; one match is loaded, multiple matches throw `InvalidOperationException` with sorted candidates, and no match returns a new instance.
- **`UpdateConfig` fan-out behavior** (exact):
  ```csharp
  public virtual IJsonConfig UpdateConfig(string updatedJsonConfig)
  {
      JsonConvert.PopulateObject(updatedJsonConfig, this);
      foreach (var subscriber in (this.ConfigUpdated?.GetInvocationList() ?? []).Cast<EventHandler<ConfigUpdatedEventArgs>>())
      {
          Task.Run(() =>
          {
              try { subscriber.Invoke(this, new ConfigUpdatedEventArgs(this)); }
              catch (Exception e) { Console.WriteLine(e.Message); throw; }
          });
      }
      return this;
  }
  ```
  Each `ConfigUpdated` subscriber is invoked on a fire-and-forget `Task.Run`; exceptions are printed to console then **re-thrown** (which surfaces as an unobserved task exception). The subscriber is invoked with `this` as sender and a fresh `ConfigUpdatedEventArgs(this)` wrapping the config itself.
  - This event then propagates **upward** through `BaseApplication.DevConfig_ConfigUpdated` / `UserSettings_ConfigUpdated` (§2.10): when any component's dev/user config `ConfigUpdated` fires, the application enqueues `Task.Run` invocations of each `DevConfigStoreUpdated` / `UserSettingsStoreUpdated` subscriber with a new `ConfigStoreUpdatedEventArgs(store)`, then fire-and-forget rewrites the whole config file.

### 6.3 `EmptyJsonConfig : JsonConfig, IJsonConfig` — `Config/EmptyJsonConfig.cs`

- ctors `()` / `(string schemaFileName)` / `(string fileName, Assembly assembly)` (all delegate to `JsonConfig`). Public, non-abstract.

### 6.4 `JsonConfigConverter : JsonConverter` — `Config/JsonConfigConverter.cs`

- `CanConvert`: `typeof(IConfigStore).GetTypeInfo().IsAssignableFrom(objectType.GetTypeInfo())`.
- `ReadJson`: if `reader.TokenType != JsonToken.StartObject` → null. Derives the concrete type name from `reader.Path` (extracts between `"list['"` and `"']"`, ucfirst); `Type.GetType(type)`; if found: `JObject.Load(reader)`, `JToken.Parse(...).ToObject(jsonConfigType)`, cast to `IJsonConfig`; on `JsonSerializationException` → `Activator.CreateInstance(jsonConfigType)`. If type unresolved → `new EmptyJsonConfig()`.
- `WriteJson`: `serializer.Serialize(writer, value)`.

### 6.5 `ConfigStore : IConfigStore` — `Config/ConfigStore.cs`

```csharp
[JsonProperty(ItemConverterType = typeof(JsonConfigConverter))]
public IDictionary<string, IJsonConfig> List { get; } = new Dictionary<string, IJsonConfig>();
```
- Used as the deserialization target for both `dev-config.json` and `user-settings.json` (see `BaseApplication.InitDevConfigAsync`/`InitUserSettingsAsync` — `JsonConvert.DeserializeObject<ConfigStore>(text, JsonSettings.SerializerSettings)`).

### 6.6 `ComponentConfig<TDevConfig, TUserSettings> : IElementConfig` — `Config/ComponentConfig\`2.cs`

- constraints `TDevConfig : IJsonConfig, new()`, `TUserSettings : IJsonConfig, new()`;
- `public IJsonConfig DevConfig { get; set; } = new TDevConfig();`
- `public IJsonConfig UserSettings { get; set; } = new TUserSettings();`

### 6.7 `JsonSettings` (static) — `JsonSettings.cs`

```csharp
public static JsonSerializerSettings SerializerSettings =>
    new()
    {
        Formatting = Formatting.None,
        NullValueHandling = NullValueHandling.Ignore,
        ContractResolver = new OrderedCamelCasePropertyNamesContractResolver(),
        FloatFormatHandling = FloatFormatHandling.String,
        ReferenceLoopHandling = ReferenceLoopHandling.Serialize,
    };
```

**`OrderedCamelCasePropertyNamesContractResolver : CamelCasePropertyNamesContractResolver`** — `OrderedCamelCasePropertyNamesContractResolver.cs`:
- `Override CreateProperties` orders `p.Order ?? int.MaxValue` then `p.PropertyName`.

### 6.8 Constants configuration

**`ConstantsConfig` (POCO, defaults)** — `Config/ConstantsConfig.cs`:
```csharp
[JsonProperty("applicationDevConfigFileName")] string ApplicationDevConfigFileName = "dev-config.json";
[JsonProperty("applicationUserSettingsFileName")] string ApplicationUserSettingsFileName = "user-settings.json";
[JsonProperty("configFolderName")] string ConfigFolderName = "Config";
[JsonProperty("configFolderBasePath")] string ConfigFolderBasePath = "";
[JsonProperty("dependenciesFolderName")] string DependenciesFolderName = "Dependencies";
[JsonProperty("modulesFolderPath")] string ModulesFolderPath = "Modules";
[JsonProperty("pluginsFolderPath")] string PluginsFolderPath = System.IO.Path.Combine("Modules", "Plugins");
```

**`Constants` (static holder)** — `Constants.cs`:
- static `OptionSet` fields:
  ```csharp
  public static OptionSet ConstantsFileArgs { get; } = new() { { "c|constants=", "The path to the constants file to be used.", value => { } } };
  public static OptionSet InstanceArgs { get; } = new() { { "i|instance=", "The instance of the application.", value => { } } };
  ```
- `public static ConstantsConfig Current { get; private set; } = new();`
- forwarding props: `ApplicationDevConfigFileName`, `ApplicationUserSettingsFileName`, `ConfigFolderName`, `ConfigFolderBasePath`, `DependenciesFolderName`, `ModulesFolderPath`, `PluginsFolderPath` → all `Current.<prop>`.
- `Initialize(ConstantsConfig? config)` — thread-safe, **first-call-wins** (uses `Lock` on net9+/`object SyncLock` otherwise); no-op if arg null or already initialized.
- `ResetForTests()` — resets `isInitialized=false` and `Current = new ConstantsConfig()`.
- `GetInstance(string[] args)` — parses `-i/--instance`, default `"default"`.
- `GetInstanceFolder(string[] args)` — parses `-i/--instance`, returns string (used by `InstanceFolderName`).

**`ConstantsInitializer`** — `Config/ConstantsInitializer.cs`:
- `LoadFromFile(string? path)` — resolves relative path against `Environment.CurrentDirectory`; deserializes `ConstantsConfig`; logs error/returns null on missing/invalid.
- `CreateFromArgs(string[]? args)` — Mono.Options `OptionSet { "c|constants=" }` parse; returns `LoadFromFile(file)`.
- `AutoLoad(string? explicitPath, string[]? args)` — explicit path first, else args.

**`UtcDateTimeConverter : JsonConverter<DateTime>`** — `Converters/UtcDateTimeConverter.cs` (System.Text.Json):
- `Read`: `DateTime.TryParse(reader.GetString() ?? "", ...)` → dateTime, else `DateTime.MinValue`.
- `Write`: `writer.WriteStringValue(value.ToUniversalTime().ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ssZ", CultureInfo.InvariantCulture))`.

### 6.9 `BaseApplicationOptions : IOptionsProvider` — `CommandLine/BaseApplicationOptions.cs`

```csharp
public BaseApplicationOptions() { this.OptionSet = [.. Constants.InstanceArgs, .. Constants.ConstantsFileArgs]; }
public OptionSet OptionSet { get; }
```
`IOptionsProvider` — `CommandLine/IOptionsProvider.cs`:
```csharp
OptionSet OptionSet { get; }
```

**`TopshelfOptions : IOptionsProvider`** — `Topshelf/CommandLine/TopshelfOptions.cs`: `public OptionSet OptionSet => ServiceFactory.TopshelfArgs;`.
**`Topshelf.ServiceFactory.TopshelfArgs`** — `Topshelf/ServiceFactory.cs`:
```csharp
public static OptionSet TopshelfArgs { get; } = new OptionSet()
    { { "topshelf-args=", "The command line arguments for Topshelf. See\nhttp://docs.topshelf-project.com/en/latest/overview/commandline.html", value => { } } };
```
- `GetTopshelfArgs(string[] args)` parses `--topshelf-args=` value.

---

## 7. Pattern index (identified in source)

- **Reflection scanning:** `Assembly.LoadFrom(dll)` + `assembly.GetTypes().Where(t => interface.IsAssignableFrom(t) && t.IsClass && !t.IsAbstract)` + `services.AddSingleton(interface, concrete)` in `DefaultConfiguration.ScanRegistrations<TType>` (`DependencyInjection/DefaultConfiguration.cs`). Not `MetadataLoadContext` (no usage found).
- **Assembly resolution:** `AppDomain.CurrentDomain.AssemblyResolve` hooked in `ServiceFactory.RunAsync`, `Topshelf.ServiceFactory.Run`, `CloudService.RunAsync`; handler `AssemblyResolver.ComponentResolver` loads via `Assembly.LoadFile` with fallback probing of `AppContext.BaseDirectory`, `ModulesFolderPath`, `ModulesFolderPath/DependenciesFolderName`, recursive modules scan, and (DEBUG-only) `~/.nuget/packages` (Reflection/AssemblyResolver.cs).
- **Single-instance:** process-name counting `Process.GetProcessesByName(current).Length > 1` + `Console.ReadKey()` wait — `ServiceStartupCoordinator.EnsureSingleInstance` (`ServiceHosting/ServiceStartupCoordinator.cs`); identical inline logic in `Topshelf.ServiceFactory.Run` and (non-returning) in `CloudService.RunAsync`. **No named mutex.**
- **AppDomain assembly resolve** — see above (`AppDomain.CurrentDomain.AssemblyResolve`).
- **Static Constants:** `static class Constants` exposing a `static ConstantsConfig Current` with `Initialize`/`ResetForTests`, plus static `OptionSet`s `ConstantsFileArgs` and `InstanceArgs` (`Constants.cs`, `Config/ConstantsConfig.cs`).
- **Mono.Options CLI:** used throughout for option parsing: `IModule.CommandLineOptions`, `BaseApplicationOptions`, `IOptionsProvider`, `Constants.InstanceArgs`/`ConstantsFileArgs`, `ConstantsInitializer.CreateFromArgs`, `Constants.GetInstance(GetInstanceFolder)`, `ServiceFactory`/`Topshelf.ServicesFactory` `--topshelf-args`. (NuGet package `Mono.Options`.)

---

## 8. File manifest (all files read for this reference)

Abstractions: `src/Xpleria.LightFrame.Abstractions/` — `IApplication.cs`, `IApplicationContext.cs`, `IComponent.cs`, `IElement.cs`, `IFirstClassElement.cs`, `IModule.cs`, `IModule\`1.cs`, `IModule\`2.cs`, `IPlugin.cs`, `Service/IApplicationStartupConfig.cs`, `Service/IService.cs`, `Service/IService\`1.cs`, `Service/IServiceInfo.cs`, `Config/ConfigUpdatedEventArgs.cs`, `Config/ConfigStoreUpdatedEventArgs.cs`, `Config/IConfigStore.cs`, `Config/IElementConfig.cs`, `Config/IJsonConfig.cs`, `Enums/ComponentType.cs`, `Enums/HostingEnvironmentType.cs`, `Enums/NotificationType.cs`.

Core: `src/Xpleria.LightFrame/` — `BaseApplication.cs`, `BaseElement.cs`, `BaseFirstClassElement.cs`, `BaseModule.cs`, `BaseModule\`1.cs`, `BaseModule\`2.cs`, `ApplicationService.cs`, `ConsoleApplication.cs`, `ConsoleComponent.cs`, `ConsoleModule\`2.cs`, `ConsolePlugin.cs`, `GenericService\`1.cs`, `JsonSettings.cs`, `Constants.cs`, `ServiceFactory.cs`, `OrderedCamelCasePropertyNamesContractResolver.cs`, `CommandLine/BaseApplicationOptions.cs`, `CommandLine/IOptionsProvider.cs`, `Logging/LightFrameLogging.cs`, `Logging/LogFactory.cs`, `Reflection/AssemblyResolver.cs`, `ServiceHosting/ServiceLifecycleRunner.cs`, `ServiceHosting/ServiceSignalRegistrar.cs`, `ServiceHosting/ServiceStartupCoordinator.cs`, `Config/JsonConfig.cs`, `Config/EmptyJsonConfig.cs`, `Config/JsonConfigConverter.cs`, `Config/ConfigStore.cs`, `Config/ComponentConfig\`2.cs`, `Config/ConstantsConfig.cs`, `Config/ConstantsInitializer.cs`, `Converters/UtcDateTimeConverter.cs`, `DependencyInjection/DefaultConfiguration.cs`, `Service/ServiceInfo.cs`, `Service/ApplicationStartupConfig.cs`, `Extensions/UrlStringExtension.cs`.

Web: `src/Xpleria.LightFrame.Web/` — `WebApplication.cs`, `WebModule\`2.cs`, `WebPlugin.cs`, `WebService.cs`, `Browser.cs`, `SignalR/Hubs/LogHub.cs`, `SignalR/Hubs/NotificationHub.cs`, `SignalR/Hubs/SettingsHub.cs`, `SignalR/SignalRMapping\`1.cs`, `Settings/WebSettings.cs`, `Settings/PluginWebSettings.cs`, `Cors/CorsPolicy.cs`, `Mvc/MvcRouteMapping.cs`, `DependencyInjection/DefaultWebConfiguration.cs`, `Extensions/HttpContextExtensions.cs`, `Extensions/EndpointExtensions.cs`.

Web.Abstractions: `src/Xpleria.LightFrame.Web.Abstractions/` — `IWebModule.cs`, `IWebPlugin.cs`, `ISelfHostModule.cs`, `ISelfHostApplication.cs`, `ICloudModule.cs`, `ICloudApplication.cs`, `SignalR/ISignalRMapping.cs`, `Mvc/IMvcRouteMapping.cs`, `Settings/IWebSettings.cs`, `Settings/IPluginWebSettings.cs`, `Settings/ISelfHostSettings.cs`, `Cors/ICorsPolicy.cs`, `Config/ISelfHostDevConfig.cs`.

SelfHost: `src/Xpleria.LightFrame.SelfHost/` — `SelfHostApplication.cs`, `SelfHostModule\`2.cs`, `SelfHostService.cs`, `GenericSelfHostService\`2.cs`, `Hosting/SelfHost.cs`, `ServiceFactory.cs`, `Settings/SelfHostSettings.cs`, `Config/SelfHostDevConfig.cs`.

Cloud: `src/Xpleria.LightFrame.Cloud/` — `CloudApplication.cs`, `CloudModule\`2.cs`, `CloudService.cs`, `Hosting/CloudHost.cs`.

NLog: `src/Xpleria.LightFrame.NLog/` — `LightFrameLoggingBuilderExtensions.cs`, `LoggingConstants.cs`, `NLogConfig.cs`.

Topshelf: `src/Xpleria.LightFrame.Topshelf/` — `ServiceFactory.cs`, `CommandLine/TopshelfOptions.cs`. SelfHost.Topshelf: `src/Xpleria.LightFrame.SelfHost.Topshelf/ServiceFactory.cs`.