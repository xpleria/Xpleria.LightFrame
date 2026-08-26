// -------------------------------------------------------------------------------
// <copyright file="BaseApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mono.Options;
using Newtonsoft.Json;
using Xpleria.LightFrame.CommandLine;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;

/// <summary>
/// The base class for a web application.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="BaseApplication"/> class
/// and loads all the modules.
/// </remarks>
/// <param name="serviceProvider">The application-wide IoC container.</param>
/// <param name="applicationStartupConfig">The startup configuration of the application.</param>
/// <param name="logger">The logging service.</param>
public abstract class BaseApplication(IServiceProvider serviceProvider, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger) : IApplication, IApplicationContext
{
    // Backs initialization waits with a genuine awaitable, instead of forcing a thread-pool
    // thread to sit blocked on a ManualResetEvent the way the IApplication/IComponent default
    // interface implementations would.
    private readonly TaskCompletionSource initializationTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc/>
    public event EventHandler<ConfigStoreUpdatedEventArgs>? DevConfigStoreUpdated;

    /// <inheritdoc/>
    public event EventHandler<ConfigStoreUpdatedEventArgs>? UserSettingsStoreUpdated;

    /// <inheritdoc/>
    public CancellationToken CancellationToken { get; } = applicationStartupConfig.CancellationToken;

    /// <inheritdoc/>
    public virtual IComponentConfig ComponentConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

    /// <inheritdoc/>
    public ComponentType ComponentType => ComponentType.Application;

    /// <inheritdoc/>
    public string ConfigFolderPath => Path.Combine(Constants.ConfigFolderBasePath, Constants.ConfigFolderName, this.InstanceFolderName);

    /// <inheritdoc/>
    public IConfigStore? DevConfigStore { get; private set; }

    /// <inheritdoc/>
    public HostingEnvironmentType HostingEnvironment { get; } = applicationStartupConfig.HostingEnvironment;

    /// <inheritdoc/>
    public virtual string Icon { get; protected set; } = string.Empty;

    /// <inheritdoc/>
    public string Instance { get; protected set; } = string.Empty;

    /// <inheritdoc/>
    public string InstanceFolderName => Constants.GetInstanceFolder(Environment.GetCommandLineArgs());

    /// <inheritdoc/>
    public virtual string Name { get; protected set; } = applicationStartupConfig.ServiceInfo.Name;

    /// <inheritdoc/>
    public IServiceProvider ServiceProvider { get; } = serviceProvider;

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
    /// Gets or sets a value indicating whether the application is initialized.
    /// </summary>
    protected bool IsInitialized { get; set; }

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
    public static bool ConfigureDevConfig(string assemblyQualifiedName, IConfigStore devConfigStore, IComponentConfig componentConfig, EventHandler<ConfigUpdatedEventArgs>? devConfigUpdated = null)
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
        else if (componentConfig.DevConfig.GetType().FullName != typeof(EmptyJsonConfig).FullName)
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
    /// Configures the given UserSettingsContainer.
    /// </summary>
    /// <param name="assemblyQualifiedName">The assembly qualified name of the component.</param>
    /// <param name="userSettingsStore">The user settings container.</param>
    /// <param name="componentConfig">The configuration of the component.</param>
    /// <param name="userSettingsUpdated">The event triggered when the user settings are updated.</param>
    /// <param name="logger">The logging service.</param>
    /// <returns>Returns if the user settings container was updated.</returns>
    public static bool ConfigureUserSettings(string assemblyQualifiedName, IConfigStore userSettingsStore, IComponentConfig componentConfig, EventHandler<ConfigUpdatedEventArgs>? userSettingsUpdated = null, ILogger? logger = null)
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
        else if (componentConfig.UserSettings.GetType().FullName != typeof(EmptyJsonConfig).FullName)
        {
            var errorMessage = $"Cannot load user settings without a schema. Type: {componentConfig.UserSettings.GetType().FullName}";
            if (logger != null)
            {
                if (logger.IsEnabled(LogLevel.Error))
                {
                    logger.LogError("{message}", errorMessage);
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
        var devConfigSchemaList = new Dictionary<string, string>();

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
        var module = this.ServiceProvider.GetServices<IModule>().FirstOrDefault(m => typeof(TConcreteType).IsAssignableFrom(m.GetType()));
        return module is null ? null : (TConcreteType)module;
    }

    /// <inheritdoc/>
    public TConcreteType? GetPlugin<TConcreteType>()
        where TConcreteType : class, IPlugin
    {
        var plugin = this.ServiceProvider.GetServices<IPlugin>().FirstOrDefault(p => typeof(TConcreteType).IsAssignableFrom(p.GetType()));
        return plugin is null ? null : (TConcreteType)plugin;
    }

    /// <inheritdoc/>
    public IDictionary<string, string> GetUserSettingsSchemaList()
    {
        if (this.UserSettingsStore == null)
        {
            return ImmutableDictionary<string, string>.Empty;
        }

        return this.UserSettingsStore.List.ToDictionary(item => item.Key, item => item.Value.Schema);
    }

    /// <inheritdoc/>
    public void Init()
    {
        if (!this.TryBeginInit())
        {
            return;
        }

        if (this.TryHandleHelpRequest())
        {
            return;
        }

        // Preserves the original fire-and-forget behaviour: Init() kicks the pipeline off and
        // returns immediately. Callers that need to know when it's done use WaitForInitialization()
        // or, on the async path, InitAsync()/WaitForInitializationAsync().
        Task.Run(() => this.RunInitPipelineAsync(CancellationToken.None));
    }

    /// <inheritdoc/>
    public async Task InitAsync(CancellationToken cancellationToken = default)
    {
        if (!this.TryBeginInit())
        {
            // Already initialized (or initialization already in flight) - just await completion.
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
    public virtual void Notify(string message, NotificationType notificationType)
    {
        this.Notify(message, notificationType, 0);
    }

    /// <inheritdoc/>
    public virtual void Notify(string message, NotificationType notificationType, int duration)
    {
        switch (notificationType)
        {
            case NotificationType.Error:
                this.Logger.LogError("{message}", message);
                break;
            case NotificationType.Info:
                if (this.Logger.IsEnabled(LogLevel.Information))
                {
                    this.Logger.LogInformation("{message}", message);
                }

                break;
            case NotificationType.Success:
                if (this.Logger.IsEnabled(LogLevel.Information))
                {
                    this.Logger.LogInformation("{message}", message);
                }

                break;
            case NotificationType.Warning:
                if (this.Logger.IsEnabled(LogLevel.Warning))
                {
                    this.Logger.LogWarning("{message}", message);
                }

                break;
        }
    }

    /// <inheritdoc/>
    public virtual Task NotifyAsync(string message, NotificationType notificationType)
    {
        return this.NotifyAsync(message, notificationType, 0);
    }

    /// <inheritdoc/>
    public virtual Task NotifyAsync(string message, NotificationType notificationType, int duration)
    {
        this.Notify(message, notificationType, duration);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void WaitForInitialization()
    {
        this.initializationTcs.Task.GetAwaiter().GetResult();
    }

    /// <inheritdoc/>
    public Task WaitForInitializationAsync(CancellationToken cancellationToken = default)
    {
        return cancellationToken.CanBeCanceled
            ? this.initializationTcs.Task.WaitAsync(cancellationToken)
            : this.initializationTcs.Task;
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
    /// Initializes the config file and list for application,
    /// modules and plugins.
    /// </summary>
    /// <returns>A task that completes once the configuration has been initialized.</returns>
    protected async Task InitConfigAsync()
    {
        if (Constants.ApplicationDevConfigFileName == Constants.ApplicationUserSettingsFileName)
        {
            throw new ApplicationException($"Dev Config and User Settings file have the same names: {Constants.ApplicationDevConfigFileName}");
        }

        await this.InitDevConfigAsync().ConfigureAwait(false);
        await this.InitUserSettingsAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Initializes the command line options of the application.
    /// </summary>
    protected void InitCommandLineOptions()
    {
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

        var configFilePath = Path.Combine(this.ConfigFolderPath, Constants.ApplicationDevConfigFileName);
        if (!File.Exists(configFilePath))
        {
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("File: {fileName} does not exist. Creating new file.", configFilePath);
            }

            await using var stream = new FileStream(configFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
        }

        var devConfigString = string.Empty;
        await using (var stream = new FileStream(configFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true))
        using (var reader = new StreamReader(stream))
        {
            devConfigString = await reader.ReadToEndAsync().ConfigureAwait(false);
        }

        if (string.IsNullOrEmpty(devConfigString))
        {
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("File: {fileName} is empty. Generating default config.", configFilePath);
            }

            this.DevConfigStore = new ConfigStore();
        }
        else
        {
            try
            {
                this.DevConfigStore = JsonConvert.DeserializeObject<ConfigStore>(devConfigString, JsonSettings.SerializerSettings) ?? new ConfigStore();
            }
            catch (JsonException)
            {
                BackupInvalidConfigFile(configFilePath);
                this.DevConfigStore = new ConfigStore();
            }
        }

        var assemblyQualifiedName = this.ComponentConfig.DevConfig.GetType().AssemblyQualifiedName;
        if (!string.IsNullOrEmpty(assemblyQualifiedName))
        {
            ConfigureDevConfig(assemblyQualifiedName, this.DevConfigStore, this.ComponentConfig, this.DevConfig_ConfigUpdated);
        }

        foreach (var module in this.ScannedModules)
        {
            assemblyQualifiedName = module.ComponentConfig.DevConfig.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureDevConfig(assemblyQualifiedName, this.DevConfigStore, module.ComponentConfig, this.DevConfig_ConfigUpdated);
            }
        }

        foreach (var plugin in this.ScannedPlugins)
        {
            assemblyQualifiedName = plugin.ComponentConfig.DevConfig.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureDevConfig(assemblyQualifiedName, this.DevConfigStore, plugin.ComponentConfig, this.DevConfig_ConfigUpdated);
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

        var configFilePath = Path.Combine(this.ConfigFolderPath, Constants.ApplicationUserSettingsFileName);
        if (!File.Exists(configFilePath))
        {
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("File: {fileName} does not exist. Creating new file.", configFilePath);
            }

            await using var stream = new FileStream(configFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
        }

        var userSettingsString = string.Empty;
        await using (var stream = new FileStream(configFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true))
        using (var reader = new StreamReader(stream))
        {
            userSettingsString = await reader.ReadToEndAsync().ConfigureAwait(false);
        }

        if (string.IsNullOrEmpty(userSettingsString))
        {
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("File: {fileName} is empty. Generating default config.", configFilePath);
            }

            this.UserSettingsStore = new ConfigStore();
        }
        else
        {
            try
            {
                this.UserSettingsStore = JsonConvert.DeserializeObject<ConfigStore>(userSettingsString, JsonSettings.SerializerSettings) ?? new ConfigStore();
            }
            catch (JsonException)
            {
                BackupInvalidConfigFile(configFilePath);
                this.UserSettingsStore = new ConfigStore();
            }
        }

        var assemblyQualifiedName = this.ComponentConfig.UserSettings.GetType().AssemblyQualifiedName;
        if (!string.IsNullOrEmpty(assemblyQualifiedName))
        {
            ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsStore, this.ComponentConfig, this.UserSettings_ConfigUpdated, this.Logger);
        }

        foreach (var module in this.ScannedModules)
        {
            assemblyQualifiedName = module.ComponentConfig.UserSettings.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsStore, module.ComponentConfig, this.UserSettings_ConfigUpdated, this.Logger);
            }
        }

        foreach (var plugin in this.ScannedPlugins)
        {
            assemblyQualifiedName = plugin.ComponentConfig.UserSettings.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsStore, plugin.ComponentConfig, this.UserSettings_ConfigUpdated, this.Logger);
            }
        }

        await this.UpdateConfigFileAsync(configFilePath, this.UserSettingsStore).ConfigureAwait(false);
    }

    /// <summary>
    /// Initializes the given module.
    /// </summary>
    /// <param name="module">The module to be initialized.</param>
    protected virtual void InitModule(IModule module)
    {
        module.Init();
        module.Enable();
        this.LoadedModules.Add(module);
    }

    /// <summary>
    /// Asynchronously initializes the given module.
    /// </summary>
    /// <param name="module">The module to be initialized.</param>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once the module has been initialized and enabled.</returns>
    /// <remarks>
    /// The default implementation delegates to the synchronous <see cref="InitModule"/> so that any
    /// existing override of it keeps being honoured. Override this member directly (instead of
    /// <see cref="InitModule"/>) for a genuinely asynchronous, non-blocking module start-up sequence,
    /// e.g. calling <c>module.InitAsync(cancellationToken)</c> / <c>module.EnableAsync(cancellationToken)</c>.
    /// </remarks>
    protected virtual Task InitModuleAsync(IModule module, CancellationToken cancellationToken = default)
    {
        this.InitModule(module);
        return Task.CompletedTask;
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
                        this.Logger.LogTrace(" -- Initializing Module: {module}", module.Name);
                    }

                    await this.InitModuleAsync(module, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    this.FailedModules.Add(module);
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(e, "{message}", e.Message);
                    }
                }
            }
            else
            {
                this.ConflictedModules.Add(module);
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(" xx Cannot load '{module}' due to conflicts", module.Name);
                }
            }
        }
    }

    /// <summary>
    /// This method is called when the application is closing
    /// and the cancellation token flag is set.
    /// </summary>
    protected virtual void OnExit()
    {
    }

    /// <summary>
    /// This method is called when the application is closing
    /// and the cancellation token flag is set.
    /// </summary>
    protected virtual void OnInit()
    {
    }

    /// <summary>
    /// Updates the given file with the given Config Container.
    /// </summary>
    /// <param name="fileName">The path to the config file.</param>
    /// <param name="configStore">The config store object.</param>
    /// <returns>A task that completes once the config file has been updated.</returns>
    protected async Task UpdateConfigFileAsync(string fileName, IConfigStore configStore)
    {
        try
        {
            await using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
            using var writer = new StreamWriter(stream);
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("Updating config in file: {fileName}", fileName);
            }

            await writer.WriteLineAsync(JsonConvert.SerializeObject(configStore, Formatting.Indented, JsonSettings.SerializerSettings)).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Unable to access file: {fileName}", fileName);
            }
        }
        catch (ArgumentException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Argument exception for file path: {fileName}", fileName);
            }
        }
        catch (PathTooLongException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Unable to access config file: {fileName}, path too long. Consider moving the base folder of the application closer to the drive.", fileName);
            }
        }
        catch (DirectoryNotFoundException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Directory not found for the file path: {fileName}. Please check if all folders in the path exist.", fileName);
            }
        }
        catch (NotSupportedException e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "Cannot access config file: {fileName}. NotSupportedException.", fileName);
            }
        }
        catch (JsonSerializationException e)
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

        for (var iteration = 1; ; iteration++)
        {
            var backupFilePath = Path.Combine(directory, $"{fileName}.{date}.{iteration}{extension}");
            try
            {
                File.Move(configFilePath, backupFilePath);
                return;
            }
            catch (IOException) when (File.Exists(backupFilePath))
            {
            }
        }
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
            Task.Run(() =>
            {
                try
                {
                    subscriber.Invoke(this, new ConfigStoreUpdatedEventArgs(this.DevConfigStore));
                }
                catch (Exception e)
                {
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(e, "{message}", e.Message);
                    }

                    throw;
                }
            });
        }

        _ = this.UpdateConfigFileAsync(Path.Combine(this.ConfigFolderPath, Constants.ApplicationDevConfigFileName), this.DevConfigStore);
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
    /// Runs the scan-for-modules / show-help guard shared by <see cref="Init"/> and <see cref="InitAsync"/>.
    /// </summary>
    /// <returns><see langword="true"/> if this call should proceed to run the init pipeline; <see langword="false"/> if the application was already initialized.</returns>
    private bool TryBeginInit()
    {
        if (this.IsInitialized)
        {
            return false;
        }

        this.IsInitialized = true;
        this.Logger.LogTrace(" ==== Initialising Application ==== ");

        if (this.Logger.IsEnabled(LogLevel.Information))
        {
            this.Logger.LogInformation("Application Instance: {instance}", this.Instance);
        }

        this.Logger.LogTrace(" ==== Scanning for Modules and Plugins ==== ");
        ((List<IModule>)this.ScannedModules).AddRange(this.ServiceProvider.GetServices<IModule>());
        if (this.Logger.IsEnabled(LogLevel.Debug))
        {
            this.Logger.LogDebug(" -- Scanned modules: {count} --", this.ScannedModules.Count);
        }

        this.Logger.LogTrace(" ==== Scanning Pluggins ==== ");
        ((List<IPlugin>)this.ScannedPlugins).AddRange(this.ServiceProvider.GetServices<IPlugin>());
        if (this.Logger.IsEnabled(LogLevel.Debug))
        {
            this.Logger.LogDebug(" -- Scanned plugins: {count} --", this.ScannedPlugins.Count);
        }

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
    /// Runs command line options, config and module initialization, and finally <see cref="OnInit"/>,
    /// signalling the <see cref="TaskCompletionSource"/> when done (or on failure).
    /// </summary>
    private async Task RunInitPipelineAsync(CancellationToken cancellationToken)
    {
        try
        {
            this.InitCommandLineOptions();
            await this.InitConfigAsync().ConfigureAwait(false);
            await this.InitModulesAsync(cancellationToken).ConfigureAwait(false);
            this.OnInit();
        }
        catch (Exception e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "An exception occurred during the initialization of the application: {message}", e.Message);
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
            Task.Run(() =>
            {
                try
                {
                    subscriber.Invoke(this, new ConfigStoreUpdatedEventArgs(this.UserSettingsStore));
                }
                catch (Exception e)
                {
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(e, "{message}", e.Message);
                    }

                    throw;
                }
            });
        }

        _ = this.UpdateConfigFileAsync(Path.Combine(this.ConfigFolderPath, Constants.ApplicationUserSettingsFileName), this.UserSettingsStore);
    }
}
