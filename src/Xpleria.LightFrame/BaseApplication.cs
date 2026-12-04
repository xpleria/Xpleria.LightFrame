// -------------------------------------------------------------------------------
// <copyright file="BaseApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mono.Options;
using Xpleria.LightFrame.CommandLine;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Diagnostics;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;

/// <summary>
/// The base class for a web application.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="BaseApplication"/> class
/// and loads all the modules.
/// </remarks>
/// <param name="applicationStartupConfig">The startup configuration of the application.</param>
/// <param name="logger">The logging service.</param>
/// <remarks>
/// The application-wide <see cref="IServiceProvider"/> is deliberately not a constructor
/// parameter: there is exactly one <c>Build()</c> in the hosting spine, and the provider is bound
/// to the application once, immediately after it — never during compose. Framework applications
/// (<see cref="ConsoleApplication"/>, web/self-host/cloud applications) are constructed by DI from
/// the startup config and logger alone; external <see cref="IApplicationContext"/> implementations
/// bind their provider themselves.
/// </remarks>
public abstract class BaseApplication(IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger)
    : BaseFirstClassElement(applicationStartupConfig.ServiceInfo.Name, ComponentType.Application), IApplication, IApplicationContext
{
    // Backs initialization waits with a genuine awaitable, instead of forcing a thread-pool
    // thread to sit blocked on a ManualResetEvent the way the IApplication/IElement default
    // interface implementations would.
    private readonly TaskCompletionSource initializationTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Single-flight load state for the load moment (compose → load → pipeline → start). The load
    // task is cached once; a faulted task stays cached, so a failed load is never retried.
#if NET9_0_OR_GREATER
    private readonly Lock loadGate = new();
#else
    private readonly object loadGate = new();
#endif
    private Task? loadTask;

    private bool initializationStarted;
    private bool scanned;
    private bool commandLineOptionsParsed;
    private IServiceProvider? boundServiceProvider;

    /// <inheritdoc/>
    public event EventHandler<ConfigStoreUpdatedEventArgs>? DevConfigStoreUpdated;

    /// <inheritdoc/>
    public event EventHandler<ConfigStoreUpdatedEventArgs>? UserSettingsStoreUpdated;

    /// <inheritdoc/>
    public CancellationToken CancellationToken { get; } = applicationStartupConfig.CancellationToken;

    /// <inheritdoc/>
    public ILightFramePaths Root => this.ServiceProvider.GetRequiredService<ILightFramePaths>();

    /// <inheritdoc/>
    public string ConfigFolderPath => this.Root.ConfigFolderPath;

    /// <inheritdoc/>
    public IConfigStore? DevConfigStore { get; private set; }

    /// <inheritdoc/>
    public HostingEnvironmentType HostingEnvironment { get; } = applicationStartupConfig.HostingEnvironment;

    /// <inheritdoc/>
    public string Instance { get; protected set; } = string.Empty;

    /// <inheritdoc/>
    public string InstanceFolderName => this.Root.InstanceFolderName;

    /// <inheritdoc/>
    public IServiceProvider ServiceProvider => this.boundServiceProvider ?? throw new InvalidOperationException("The application service provider is not bound yet; it is assigned once by the hosting spine after the host is built.");

    /// <inheritdoc/>
    public IConfigStore? UserSettingsStore { get; private set; }

    /// <summary>
    /// Gets the list of modules that weren't loaded due to conflicts.
    /// </summary>
    protected IList<IModule> ConflictedModules { get; } = [];

    /// <summary>
    /// Gets the list of modules that failed to load.
    /// </summary>
    protected IList<IModule> FailedModules { get; } = [];

    /// <summary>
    /// Gets the list of loaded modules.
    /// </summary>
    protected IList<IModule> LoadedModules { get; } = [];

    /// <summary>
    /// Gets the logging service.
    /// </summary>
    protected ILogger Logger { get; } = logger;

    /// <summary>
    /// Gets the list of modules that were scanned.
    /// </summary>
    protected IList<IModule> ScannedModules { get; } = [];

    /// <summary>
    /// Gets the list of modules that were scanned.
    /// </summary>
    protected IList<IPlugin> ScannedPlugins { get; } = [];

    /// <summary>
    /// Configures the given DevConfigStore.
    /// </summary>
    /// <param name="assemblyQualifiedName">The assembly qualified name of the component.</param>
    /// <param name="devConfigStore">The developer configuration store.</param>
    /// <param name="componentConfig">The configuration of the component.</param>
    /// <param name="devConfigUpdated">The event triggered when the developer config is updated.</param>
    /// <returns>Returns if the developer config store was updated.</returns>
    public static bool ConfigureDevConfig(string assemblyQualifiedName, IConfigStore devConfigStore, IElementConfig componentConfig, EventHandler<ConfigUpdatedEventArgs>? devConfigUpdated = null)
    {
        if (assemblyQualifiedName is null || componentConfig is null || devConfigStore is null)
        {
            return false;
        }

        var updated = false;
        var key = char.ToLowerInvariant(assemblyQualifiedName[0]) + assemblyQualifiedName[1..];
        if (devConfigStore.List.TryGetValue(key, out var devConfig))
        {
            componentConfig.DevConfig = devConfig;
            updated = true;
        }
        else if (!EmptyElementConfig.IsEmpty(componentConfig.DevConfig))
        {
            var assemblyInfo = assemblyQualifiedName.Split(',');
            var keysFound = devConfigStore.List.Keys.Where(aqn => aqn.Split(',')[0].Equals(assemblyInfo[0], StringComparison.InvariantCultureIgnoreCase)).ToList();
            if (keysFound.Count > 0)
            {
                foreach (var k in keysFound)
                {
                    devConfigStore.List[key] = devConfigStore.List[k];
                    componentConfig.DevConfig = devConfigStore.List[k];
                    devConfigStore.List.Remove(k);
                }
            }
            else
            {
                var newAssemblyQualifiedName = componentConfig.DevConfig.GetType().AssemblyQualifiedName;
                if (!string.IsNullOrEmpty(newAssemblyQualifiedName))
                {
                    devConfigStore.List.Add(newAssemblyQualifiedName, componentConfig.DevConfig);
                }
            }

            updated = true;
        }

        if (devConfigUpdated != null)
        {
            componentConfig.DevConfig.ConfigUpdated += devConfigUpdated;
        }

        return updated;
    }

    /// <summary>
    /// Configures the given UserSettings store.
    /// </summary>
    /// <param name="assemblyQualifiedName">The assembly qualified name of the component.</param>
    /// <param name="userSettingsStore">The user settings store.</param>
    /// <param name="componentConfig">The configuration of the component.</param>
    /// <param name="userSettingsUpdated">The event triggered when the user settings are updated.</param>
    /// <param name="logger">The logging service.</param>
    /// <returns>Returns if the user settings store was updated.</returns>
    public static bool ConfigureUserSettings(string assemblyQualifiedName, IConfigStore userSettingsStore, IElementConfig componentConfig, EventHandler<ConfigUpdatedEventArgs>? userSettingsUpdated = null, ILogger? logger = null)
    {
        if (assemblyQualifiedName is null || componentConfig is null || userSettingsStore is null)
        {
            return false;
        }

        var updated = false;
        var key = char.ToLowerInvariant(assemblyQualifiedName[0]) + assemblyQualifiedName[1..];
        if (userSettingsStore.List.TryGetValue(key, out var userSettings))
        {
            componentConfig.UserSettings = userSettings;
            updated = true;
        }
        else if (!string.IsNullOrEmpty(componentConfig.UserSettings.Schema))
        {
            var assemblyInfo = assemblyQualifiedName.Split(',');
            var keysFound = userSettingsStore.List.Keys.Where(aqn => aqn.Split(',')[0].Equals(assemblyInfo[0], StringComparison.InvariantCulture)).ToList();
            if (keysFound.Count > 0)
            {
                foreach (var k in keysFound)
                {
                    userSettingsStore.List[key] = userSettingsStore.List[k];
                    componentConfig.UserSettings = userSettingsStore.List[k];
                    userSettingsStore.List.Remove(k);
                }
            }
            else
            {
                var newAssemblyQualifiedName = componentConfig.UserSettings.GetType().AssemblyQualifiedName;
                if (!string.IsNullOrEmpty(newAssemblyQualifiedName))
                {
                userSettingsStore.List.Add(newAssemblyQualifiedName, componentConfig.UserSettings);
                }
            }

            updated = true;
        }
        else if (!EmptyElementConfig.IsEmpty(componentConfig.UserSettings))
        {
            var errorMessage = $"Cannot load user settings without a schema. Type: {componentConfig.UserSettings.GetType().FullName}";
            if (logger != null)
            {
                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError("{Message}", errorMessage);
                }
            }
            else
            {
                Console.WriteLine(errorMessage);
            }
        }

        if (userSettingsUpdated != null)
        {
            componentConfig.UserSettings.ConfigUpdated += userSettingsUpdated;
        }

        return updated;
    }

    /// <inheritdoc/>
    public IDictionary<string, string> GetDevConfigSchemaList()
    {
        var devConfigSchemaList = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var item in this.DevConfigStore?.List ?? ImmutableDictionary<string, IJsonConfig>.Empty)
        {
            devConfigSchemaList.Add(item.Key, item.Value.Schema);
        }

        return devConfigSchemaList;
    }

    /// <inheritdoc/>
    public TConcreteType? GetModule<TConcreteType>()
        where TConcreteType : class, IModule
    {
        var module = this.ServiceProvider.GetServices<IModule>().FirstOrDefault(m => m is TConcreteType);
        return module is null ? null : (TConcreteType)module;
    }

    /// <inheritdoc/>
    public TConcreteType? GetPlugin<TConcreteType>()
        where TConcreteType : class, IPlugin
    {
        var plugin = this.ServiceProvider.GetServices<IPlugin>().FirstOrDefault(p => p is TConcreteType);
        return plugin is null ? null : (TConcreteType)plugin;
    }

    /// <inheritdoc/>
    public IDictionary<string, string> GetUserSettingsSchemaList()
    {
        if (this.UserSettingsStore == null)
        {
            return ImmutableDictionary<string, string>.Empty;
        }

        return this.UserSettingsStore.List.ToDictionary(item => item.Key, item => item.Value.Schema, StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public sealed override async Task InitAsync(CancellationToken cancellationToken = default)
    {
        if (!this.TryBeginInit())
        {
            // Already initialized (or initialization already in flight) - just await completion.
            this.OnAlreadyInitialized();
            await this.WaitForInitializationAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (this.TryHandleHelpRequest())
        {
            return;
        }

        await this.RunInitPipelineAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public virtual Task NotifyAsync(string message, NotificationType notificationType)
    {
        return this.NotifyAsync(message, notificationType, 0);
    }

    /// <inheritdoc/>
    public virtual Task NotifyAsync(string message, NotificationType notificationType, int duration)
    {
        switch (notificationType)
        {
            case NotificationType.Error:
                this.Logger.LogError("{Message}", message);
                break;
            case NotificationType.Info:
                if (this.Logger.IsEnabled(LogLevel.Information))
                {
                    this.Logger.LogInformation("{Message}", message);
                }

                break;
            case NotificationType.Success:
                if (this.Logger.IsEnabled(LogLevel.Information))
                {
                    this.Logger.LogInformation("{Message}", message);
                }

                break;
            case NotificationType.Warning:
                if (this.Logger.IsEnabled(LogLevel.Warning))
                {
                    this.Logger.LogWarning("{Message}", message);
                }

                break;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public sealed override async Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
        foreach (var module in this.LoadedModules.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await module.ShutdownAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                this.FailedModules.Add(module);
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when shutting down module '{Name}': {Message}", module.Name, e.Message);
                }
            }
        }

        await this.OnShutdownAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task WaitForInitializationAsync(CancellationToken cancellationToken = default)
    {
        return cancellationToken.CanBeCanceled ? this.initializationTcs.Task.WaitAsync(cancellationToken) : this.initializationTcs.Task;
    }

    /// <summary>
    /// Gets a value indicating whether the load moment completed successfully for this application.
    /// </summary>
    public bool IsLoaded => this.loadTask?.IsCompletedSuccessfully == true;

    /// <summary>
    /// Runs the application's load moment: scans its elements from the container, parses the
    /// module command line options, and walks every scanned module's
    /// <see cref="ILoadableElement.LoadAsync"/>. Single-flight — the first caller creates the
    /// load task and everyone else awaits it; a faulted task stays cached, so a failed load is
    /// never retried.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel <b>waiting</b> for the load. The
    /// shared load task itself is bound to the application's lifetime token, never to the first
    /// caller's token — later callers share the load and must not observe its cancellation.</param>
    /// <returns>A task that completes once the application's load step has run to completion.</returns>
    public Task LoadAsync(CancellationToken cancellationToken = default)
    {
        // Single-flight: the first caller creates the task, everyone else awaits it. No bool race
        // when InitAsync and LoadAsync overlap. The shared task carries the application's
        // lifetime token, NOT the first caller's: the load outlives any one caller, and a later
        // caller must not find its load cancelled by someone else's token.
        lock (this.loadGate)
        {
            return this.loadTask ??= this.LoadCoreAsync(this.CancellationToken);
        }
    }

    /// <summary>
    /// Sets up the given module and enables it.
    /// </summary>
    /// <param name="module">The module to set up.</param>
    /// <returns>Returns true if there are conflicts.</returns>
    protected virtual bool CheckModuleForConflicts(IModule module)
    {
        return false;
    }

    /// <summary>
    /// Initializes the legacy config stores (<c>dev-config.json</c> / <c>user-settings.json</c>)
    /// for the application, modules and plugins. The stores need an
    /// <see cref="IConfigStoreSerializer"/> (the <c>Xpleria.LightFrame.NewtonsoftJson</c> package).
    /// Without one the stores are not used: start-up continues when no element declares a legacy
    /// config, and fails naming the elements when one does.
    /// </summary>
    /// <returns>A task that completes once the configuration has been initialized.</returns>
    /// <exception cref="InvalidOperationException">An element declares a legacy dev config or user
    /// settings and no <see cref="IConfigStoreSerializer"/> is registered.</exception>
    protected async Task InitConfigAsync()
    {
        if (string.Equals(this.Root.ApplicationDevConfigFileName, this.Root.ApplicationUserSettingsFileName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Dev Config and User Settings file have the same names: {this.Root.ApplicationDevConfigFileName}");
        }

        if (this.ServiceProvider.GetService<IConfigStoreSerializer>() is null)
        {
            var declaring = this.GetLegacyConfigDeclarers();
            if (declaring.Count > 0)
            {
                throw new InvalidOperationException(
                    "These elements declare a legacy dev config or user settings (IElementConfig with a JsonConfig), "
                    + $"but no {nameof(IConfigStoreSerializer)} is registered: {string.Join(", ", declaring)}. "
                    + "Reference the Xpleria.LightFrame.NewtonsoftJson package and call services.AddLightFrameNewtonsoftJson(), "
                    + "or move the settings to IComponentConfig (Xpleria.LightFrame.Configuration).");
            }

            this.Logger.LogTrace(" -- No legacy config store in use");
            return;
        }

        await this.InitDevConfigAsync().ConfigureAwait(false);
        await this.InitUserSettingsAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Initializes the command line options of the application. Idempotent: the load moment and
    /// <see cref="InitAsync"/> both call this, but the module option sets are parsed once.
    /// </summary>
    protected void InitCommandLineOptions()
    {
        if (this.commandLineOptionsParsed)
        {
            return;
        }

        this.commandLineOptionsParsed = true;
        var args = Environment.GetCommandLineArgs();
        foreach (var module in this.ScannedModules)
        {
            module.CommandLineOptions.Parse(args);
        }
    }

    /// <summary>
    /// Initializes the dev config file and list for application,
    /// modules and plugins.
    /// </summary>
    /// <returns>A task that completes once the dev config has been initialized.</returns>
    protected async Task InitDevConfigAsync()
    {
        this.Logger.LogTrace(" -- Initialising Dev Config");

        Directory.CreateDirectory(this.ConfigFolderPath);

        var configFilePath = Path.Combine(this.ConfigFolderPath, this.Root.ApplicationDevConfigFileName);
        this.DevConfigStore = await this.ReadConfigStoreAsync(configFilePath).ConfigureAwait(false);

        var assemblyQualifiedName = this.ElementConfig.DevConfig.GetType().AssemblyQualifiedName;
        if (!string.IsNullOrEmpty(assemblyQualifiedName))
        {
            ConfigureDevConfig(assemblyQualifiedName, this.DevConfigStore, this.ElementConfig, this.DevConfig_ConfigUpdated);
        }

        foreach (var elementConfig in this.ScannedModules.Select(module => module.ElementConfig))
        {
            assemblyQualifiedName = elementConfig.DevConfig.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureDevConfig(assemblyQualifiedName, this.DevConfigStore, elementConfig, this.DevConfig_ConfigUpdated);
            }
        }

        foreach (var elementConfig in this.ScannedPlugins.Select(plugin => plugin.ElementConfig))
        {
            assemblyQualifiedName = elementConfig.DevConfig.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureDevConfig(assemblyQualifiedName, this.DevConfigStore, elementConfig, this.DevConfig_ConfigUpdated);
            }
        }

        await this.UpdateConfigFileAsync(configFilePath, this.DevConfigStore).ConfigureAwait(false);
    }

    /// <summary>
    /// Initializes the user config file and list for application,
    /// modules and plugins.
    /// </summary>
    /// <returns>A task that completes once the user settings have been initialized.</returns>
    protected async Task InitUserSettingsAsync()
    {
        this.Logger.LogTrace(" -- Initialising User Settings");

        Directory.CreateDirectory(this.ConfigFolderPath);

        var configFilePath = Path.Combine(this.ConfigFolderPath, this.Root.ApplicationUserSettingsFileName);
        this.UserSettingsStore = await this.ReadConfigStoreAsync(configFilePath).ConfigureAwait(false);

        var assemblyQualifiedName = this.ElementConfig.UserSettings.GetType().AssemblyQualifiedName;
        if (!string.IsNullOrEmpty(assemblyQualifiedName))
        {
            ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsStore, this.ElementConfig, this.UserSettings_ConfigUpdated, this.Logger);
        }

        foreach (var elementConfig in this.ScannedModules.Select(module => module.ElementConfig))
        {
            assemblyQualifiedName = elementConfig.UserSettings.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsStore, elementConfig, this.UserSettings_ConfigUpdated, this.Logger);
            }
        }

        foreach (var elementConfig in this.ScannedPlugins.Select(plugin => plugin.ElementConfig))
        {
            assemblyQualifiedName = elementConfig.UserSettings.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsStore, elementConfig, this.UserSettings_ConfigUpdated, this.Logger);
            }
        }

        await this.UpdateConfigFileAsync(configFilePath, this.UserSettingsStore).ConfigureAwait(false);
    }

    private List<string> GetLegacyConfigDeclarers()
    {
        var elements = new List<IElement> { this };
        elements.AddRange(this.ScannedModules);
        elements.AddRange(this.ScannedPlugins);

        return elements
            .Where(element => !EmptyElementConfig.IsEmpty(element.ElementConfig?.DevConfig) || !EmptyElementConfig.IsEmpty(element.ElementConfig?.UserSettings))
            .Select(element => element.Name)
            .ToList();
    }

    private IConfigStoreSerializer GetConfigStoreSerializer() =>
        this.ServiceProvider.GetService<IConfigStoreSerializer>()
        ?? throw new InvalidOperationException($"The legacy config stores need an {nameof(IConfigStoreSerializer)}: reference Xpleria.LightFrame.NewtonsoftJson and call services.AddLightFrameNewtonsoftJson().");

    private async Task<IConfigStore> ReadConfigStoreAsync(string configFilePath)
    {
        var serializer = this.GetConfigStoreSerializer();

        if (!File.Exists(configFilePath))
        {
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("File: {FileName} does not exist. Creating new file.", configFilePath);
            }

            await using var creationStream = new FileStream(configFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true).ConfigureAwait(false);
        }

        var configString = string.Empty;
        var stream = new FileStream(configFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        await using (stream.ConfigureAwait(false))
        using (var reader = new StreamReader(stream))
        {
            configString = await reader.ReadToEndAsync(this.CancellationToken).ConfigureAwait(false);
        }

        if (string.IsNullOrEmpty(configString))
        {
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("File: {FileName} is empty. Generating default config.", configFilePath);
            }

            return serializer.CreateEmpty();
        }

        if (serializer.TryDeserialize(configString, out var store))
        {
            return store;
        }

        BackupInvalidConfigFile(configFilePath);
        return serializer.CreateEmpty();
    }

    /// <summary>
    /// Asynchronously initializes the given module.
    /// </summary>
    /// <param name="module">The module to be initialized.</param>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once the module has been initialized and enabled.</returns>
    protected virtual async Task InitModuleAsync(IModule module, CancellationToken cancellationToken = default)
    {
        // The load moment's telemetry: one span and one duration sample per module. The
        // instruments carry no dimensions (a module name is an unbounded dimension); the name
        // goes on the span, where cardinality is the point.
        using var activity = LightFrameDiagnostics.Hosting.StartActivity("module.load");
        activity?.SetTag("lf.module.name", module.Name);
        activity?.SetTag("lf.module.type", module.GetType().FullName);

        var started = Stopwatch.GetTimestamp();
        await module.InitAsync(cancellationToken).ConfigureAwait(false);
        this.LoadedModules.Add(module);

        LightFrameDiagnostics.ModuleLoadDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        LightFrameDiagnostics.ModulesLoaded.Add(1);
    }

    /// <summary>
    /// Checks for conflicts and lists all non-conflicting modules in
    /// <see cref="LoadedModules"/>.
    /// </summary>
    protected void InitModules()
    {
        this.InitModulesAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Asynchronously checks for conflicts and lists all non-conflicting modules in
    /// <see cref="LoadedModules"/>.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation between modules.</param>
    /// <returns>A task that completes once every scanned module has been processed.</returns>
    protected async Task InitModulesAsync(CancellationToken cancellationToken = default)
    {
        this.Logger.LogTrace(" ==== Initializing Modules ==== ");
        if (!this.ScannedModules.Any())
        {
            this.Logger.LogWarning("No modules were found!");
            return;
        }

        foreach (var module in this.ScannedModules)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!this.CheckModuleForConflicts(module))
            {
                try
                {
                    if (this.Logger.IsEnabled(LogLevel.Trace))
                    {
                        this.Logger.LogTrace(" -- Initializing Module: {Module}", module.Name);
                    }

                    await this.InitModuleAsync(module, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    this.FailedModules.Add(module);
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(e, "{Message}", e.Message);
                    }
                }
            }
            else
            {
                this.ConflictedModules.Add(module);
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(" xx Cannot load '{Module}' due to conflicts", module.Name);
                }
            }
        }
    }

    /// <summary>
    /// This method is called after application initialization succeeds.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once application-specific initialization has finished.</returns>
    protected override Task OnInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// This method is called after loaded modules have been shut down.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once application-specific shutdown has finished.</returns>
    protected override Task OnShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Updates the given file with the given Config Store.
    /// </summary>
    /// <param name="fileName">The path to the config file.</param>
    /// <param name="configStore">The config store object.</param>
    /// <returns>A task that completes once the config file has been updated.</returns>
    protected async Task UpdateConfigFileAsync(string fileName, IConfigStore configStore)
    {
        try
        {
            // Serialize before truncating the file, so a failed serialization keeps the old content.
            var content = this.GetConfigStoreSerializer().Serialize(configStore);
            var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
            await using var streamDisposal = stream.ConfigureAwait(false);
            using var writer = new StreamWriter(stream);
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("Updating config in file: {FileName}", fileName);
            }

            await writer.WriteLineAsync(content).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Unable to access file: {FileName}", fileName);
            }
        }
        catch (ArgumentException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Argument exception for file path: {FileName}", fileName);
            }
        }
        catch (PathTooLongException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Unable to access config file: {FileName}, path too long. Consider moving the base folder of the application closer to the drive.", fileName);
            }
        }
        catch (DirectoryNotFoundException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Directory not found for the file path: {FileName}. Please check if all folders in the path exist.", fileName);
            }
        }
        catch (NotSupportedException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Cannot access config file: {FileName}. NotSupportedException.", fileName);
            }
        }
        catch (ConfigStoreSerializationException e)
        {
            this.Logger.LogError(e, "Unable to serialize configuration. Possible module/plugin version mismatch.");
        }
    }

    private static void BackupInvalidConfigFile(string configFilePath)
    {
        var directory = Path.GetDirectoryName(configFilePath) ?? string.Empty;
        var fileName = Path.GetFileNameWithoutExtension(configFilePath);
        var extension = Path.GetExtension(configFilePath);
        var date = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);

        var iteration = 1;
        while (true)
        {
            var backupFilePath = Path.Combine(directory, $"{fileName}.{date}.{iteration}{extension}");
            try
            {
                File.Move(configFilePath, backupFilePath);
                return;
            }
            catch (IOException) when (File.Exists(backupFilePath))
            {
                iteration++;
            }
        }
    }

    /// <summary>
    /// The body of the application's load moment: scan elements from the container, parse the
    /// module command line options, then walk every scanned module's <see cref="ILoadableElement.LoadAsync"/>
    /// (single-flight — modules that already loaded return immediately).
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the load.</param>
    /// <returns>A task that completes once the application's declarations are loaded.</returns>
    private async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        this.EnsureScanned();
        this.InitCommandLineOptions();

        foreach (var module in this.ScannedModules)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await module.LoadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Binds the application-wide service provider, exactly once, after the hosting spine's single
    /// <c>Build()</c>. This replaces the <see langword="IServiceProvider"/> constructor parameter.
    /// </summary>
    /// <param name="serviceProvider">The application-wide service provider.</param>
    internal void BindServiceProvider(IServiceProvider serviceProvider)
    {
        if (this.boundServiceProvider is not null && !ReferenceEquals(this.boundServiceProvider, serviceProvider))
        {
            throw new InvalidOperationException("The application service provider is already bound to a different provider.");
        }

        this.boundServiceProvider ??= serviceProvider;
    }

    private static bool ShouldShowHelp()
    {
        var showHelp = false;
        var helpOption = new OptionSet()
        {
            { "h|help", "Shows the description for available command line options.", v => showHelp = true },
        };

        helpOption.Parse(Environment.GetCommandLineArgs());

        return showHelp;
    }

    private void DevConfig_ConfigUpdated(object? sender, ConfigUpdatedEventArgs eventArgs)
    {
        if (this.DevConfigStore == null)
        {
            return;
        }

        foreach (var subscriber in (this.DevConfigStoreUpdated?.GetInvocationList() ?? []).Cast<EventHandler<ConfigStoreUpdatedEventArgs>>())
        {
            _ = Task.Run(() =>
            {
                try
                {
                    subscriber.Invoke(this, new ConfigStoreUpdatedEventArgs(this.DevConfigStore));
                }
                catch (Exception e)
                {
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(e, "{Message}", e.Message);
                    }

                    throw;
                }
            }, CancellationToken.None);
        }

        _ = this.UpdateConfigFileAsync(Path.Combine(this.ConfigFolderPath, this.Root.ApplicationDevConfigFileName), this.DevConfigStore);
    }

    private void PrintHelp()
    {
        var helpOption = new OptionSet()
        {
            { "h|help", "Shows the description for available command line options.", v => { } },
        };

        helpOption.WriteOptionDescriptions(Console.Out);
        foreach (var optionSet in this.ServiceProvider.GetServices<IOptionsProvider>().Select(o => o.OptionSet))
        {
            optionSet.WriteOptionDescriptions(Console.Out);
        }

        foreach (var optionSet in this.ScannedModules.Select(m => m.CommandLineOptions))
        {
            optionSet.WriteOptionDescriptions(Console.Out);
        }

        Console.WriteLine("Press Ctrl + C to exit...");
    }

    /// <summary>
    /// Resolves the scanned modules and plugins from the container, once. The load moment and
    /// <see cref="InitAsync"/> share this so elements are never scanned (or listed) twice.
    /// </summary>
    private void EnsureScanned()
    {
        if (this.scanned)
        {
            return;
        }

        this.scanned = true;
        this.Logger.LogTrace(" ==== Scanning for Modules and Plugins ==== ");
        ((List<IModule>)this.ScannedModules).AddRange(this.ServiceProvider.GetServices<IModule>());
        if (this.Logger.IsEnabled(LogLevel.Debug))
        {
            this.Logger.LogDebug(" -- Scanned modules: {Count} --", this.ScannedModules.Count);
        }

        this.Logger.LogTrace(" ==== Scanning Pluggins ==== ");
        ((List<IPlugin>)this.ScannedPlugins).AddRange(this.ServiceProvider.GetServices<IPlugin>());
        if (this.Logger.IsEnabled(LogLevel.Debug))
        {
            this.Logger.LogDebug(" -- Scanned plugins: {Count} --", this.ScannedPlugins.Count);
        }
    }

    /// <summary>
    /// Runs the scan-for-modules / show-help guard shared by <see cref="InitAsync"/>.
    /// </summary>
    /// <returns><see langword="true"/> if this call should proceed to run the init pipeline; <see langword="false"/> if the application was already initialized.</returns>
    private bool TryBeginInit()
    {
        if (this.IsInitialized || this.initializationStarted)
        {
            return false;
        }

        this.initializationStarted = true;
        this.Logger.LogTrace(" ==== Initialising Application ==== ");

        if (this.Logger.IsEnabled(LogLevel.Information))
        {
            this.Logger.LogInformation("Application Instance: {Instance}", this.Instance);
        }

        this.EnsureScanned();

        return true;
    }

    /// <summary>
    /// Prints command line help and signals completion if help was requested.
    /// </summary>
    /// <returns><see langword="true"/> if help was shown and the caller should stop; otherwise <see langword="false"/>.</returns>
    private bool TryHandleHelpRequest()
    {
        if (!ShouldShowHelp())
        {
            return false;
        }

        this.PrintHelp();
        this.initializationTcs.TrySetResult();
        return true;
    }

    /// <summary>
    /// Runs command line options, config and module initialization, and finally <see cref="OnInitAsync(CancellationToken)"/>,
    /// signalling the <see cref="TaskCompletionSource"/> when done (or on failure).
    /// </summary>
    private async Task RunInitPipelineAsync(CancellationToken cancellationToken)
    {
        try
        {
            await this.OnBeforeInitAsync(cancellationToken).ConfigureAwait(false);
            this.InitCommandLineOptions();
            await this.InitConfigAsync().ConfigureAwait(false);
            await this.InitModulesAsync(cancellationToken).ConfigureAwait(false);
            await this.OnInitAsync(cancellationToken).ConfigureAwait(false);
            this.CompleteInitialization();
        }
        catch (Exception e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "An exception occurred during the initialization of the application: {Message}", e.Message);
            }

            this.initializationTcs.TrySetException(e);
            throw;
        }
        finally
        {
            // If an exception already completed the task above, this is a no-op.
            this.initializationTcs.TrySetResult();
        }
    }

    private void UserSettings_ConfigUpdated(object? sender, ConfigUpdatedEventArgs eventArgs)
    {
        if (this.UserSettingsStore == null)
        {
            return;
        }

        foreach (var subscriber in (this.UserSettingsStoreUpdated?.GetInvocationList() ?? []).Cast<EventHandler<ConfigStoreUpdatedEventArgs>>())
        {
            _ = Task.Run(() =>
            {
                try
                {
                    subscriber.Invoke(this, new ConfigStoreUpdatedEventArgs(this.UserSettingsStore));
                }
                catch (Exception e)
                {
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(e, "{Message}", e.Message);
                    }

                    throw;
                }
            }, CancellationToken.None);
        }

        _ = this.UpdateConfigFileAsync(Path.Combine(this.ConfigFolderPath, this.Root.ApplicationUserSettingsFileName), this.UserSettingsStore);
    }
}
