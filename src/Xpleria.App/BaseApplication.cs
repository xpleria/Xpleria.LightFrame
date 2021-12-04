// -------------------------------------------------------------------------------
// <copyright file="BaseApplication.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Lamar;
    using Microsoft.Extensions.Logging;
    using Newtonsoft.Json;
    using Xpleria.App.Config;
    using Xpleria.App.Enums;
    using Xpleria.App.Service;

    /// <summary>
    /// The base class for a web application.
    /// </summary>
    public abstract class BaseApplication : IApplication, IApplicationContext
    {
        /// <summary>
        /// The base directory of the application.
        /// </summary>
        protected static readonly string BaseDirectory = AppDomain.CurrentDomain.BaseDirectory ?? "./";

        private readonly ManualResetEvent initializationEvent = new (false);

        /// <summary>
        /// Initializes a new instance of the <see cref="BaseApplication"/> class
        /// and loads all the modules.
        /// </summary>
        /// <param name="container">The application-wide IoC container.</param>
        /// <param name="applicationStartupConfig">The startup configuration of the application.</param>
        /// <param name="logger">The logging service.</param>
        protected BaseApplication(IContainer container, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger)
        {
            if (applicationStartupConfig is null)
            {
                throw new ArgumentNullException(nameof(applicationStartupConfig));
            }

            this.Container = container ?? throw new ArgumentNullException(nameof(container));
            this.Logger = logger ?? throw new ArgumentNullException(nameof(logger));

            this.CancellationToken = applicationStartupConfig.CancellationToken;
            this.HostingEnvironment = applicationStartupConfig.HostingEnvironment;
            this.Name = applicationStartupConfig.ServiceInfo.Name;
        }

        /// <inheritdoc/>
        public event EventHandler<ConfigContainterUpdatedEventArgs>? DevConfigContainerUpdated;

        /// <inheritdoc/>
        public event EventHandler<ConfigContainterUpdatedEventArgs>? UserSettingsContainerUpdated;

        /// <inheritdoc/>
        public IContainer Container { get; }

        /// <inheritdoc/>
        public CancellationToken CancellationToken { get; }

        /// <inheritdoc/>
        public virtual IComponentConfig ComponentConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

        /// <inheritdoc/>
        public ComponentType ComponentType => ComponentType.Application;

        /// <inheritdoc/>
        public IConfigContainer? DevConfigContainer { get; private set; }

        /// <inheritdoc/>
        public HostingEnvironmentType HostingEnvironment { get; }

        /// <inheritdoc/>
        public virtual string Icon { get; protected set; } = string.Empty;

        /// <inheritdoc/>
        public virtual string Name { get; protected set; } = "App Launcher";

        /// <inheritdoc/>
        public IConfigContainer? UserSettingsContainer { get; private set; }

        /// <summary>
        /// Gets the list of modules that weren't loaded due to conflicts.
        /// </summary>
        protected IList<IModule> ConflictedModules { get; } = new List<IModule>();

        /// <summary>
        /// Gets the list of modules that failed to load.
        /// </summary>
        protected IList<IModule> FailedModules { get; } = new List<IModule>();

        /// <summary>
        /// Gets or sets a value indicating whether the application is initialized.
        /// </summary>
        protected bool IsInitialized { get; set; }

        /// <summary>
        /// Gets the list of loaded modules.
        /// </summary>
        protected IList<IModule> LoadedModules { get; } = new List<IModule>();

        /// <summary>
        /// Gets the logging service.
        /// </summary>
        protected ILogger Logger { get; }

        /// <summary>
        /// Gets the list of modules that were scanned.
        /// </summary>
        protected IList<IModule> ScannedModules { get; } = new List<IModule>();

        /// <summary>
        /// Gets the list of modules that were scanned.
        /// </summary>
        protected IList<IPlugin> ScannedPlugins { get; } = new List<IPlugin>();

        /// <summary>
        /// Configures the given DevConfigContainer.
        /// </summary>
        /// <param name="assemblyQualifiedName">The assembly qualified name of the component.</param>
        /// <param name="devConfigContainer">The developer configuration container.</param>
        /// <param name="componentConfig">The configuration of the component.</param>
        /// <param name="devConfigUpdated">The event triggered when the developer config is updated.</param>
        /// <returns>Returns if the developer config container was updated.</returns>
        public static bool ConfigureDevConfig(string assemblyQualifiedName, IConfigContainer devConfigContainer, IComponentConfig componentConfig, EventHandler<ConfigUpdatedEventArgs>? devConfigUpdated = null)
        {
            if (assemblyQualifiedName is null || componentConfig is null || devConfigContainer is null)
            {
                return false;
            }

            var updated = false;
            if (devConfigContainer.List.ContainsKey(assemblyQualifiedName))
            {
                componentConfig.DevConfig = devConfigContainer.List[assemblyQualifiedName];
                updated = true;
            }
            else if (componentConfig.DevConfig.GetType().FullName != typeof(EmptyJsonConfig).FullName)
            {
                var assemblyInfo = assemblyQualifiedName.Split(',');
                var keysFound = devConfigContainer.List.Keys.Where(aqn => aqn.Split(',')[0].Equals(assemblyInfo[0], StringComparison.InvariantCulture)).ToList();
                if (keysFound.Any())
                {
                    foreach (var key in keysFound)
                    {
                        devConfigContainer.List[assemblyQualifiedName] = devConfigContainer.List[key];
                        componentConfig.DevConfig = devConfigContainer.List[key];
                        devConfigContainer.List.Remove(key);
                    }
                }
                else
                {
                    var newAssemblyQualifiedName = componentConfig.DevConfig.GetType().AssemblyQualifiedName;
                    if (!string.IsNullOrEmpty(newAssemblyQualifiedName))
                    {
                        devConfigContainer.List.Add(newAssemblyQualifiedName, componentConfig.DevConfig);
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
        /// <param name="userSettingsContainer">The user settings container.</param>
        /// <param name="componentConfig">The configuration of the component.</param>
        /// <param name="userSettingsUpdated">The event triggered when the user settings are updated.</param>
        /// <param name="logger">The logging service.</param>
        /// <returns>Returns if the user settings container was updated.</returns>
        public static bool ConfigureUserSettings(string assemblyQualifiedName, IConfigContainer userSettingsContainer, IComponentConfig componentConfig, EventHandler<ConfigUpdatedEventArgs>? userSettingsUpdated = null, ILogger? logger = null)
        {
            if (assemblyQualifiedName is null || componentConfig is null || userSettingsContainer is null)
            {
                return false;
            }

            var updated = false;
            if (userSettingsContainer.List.ContainsKey(assemblyQualifiedName))
            {
                componentConfig.UserSettings = userSettingsContainer.List[assemblyQualifiedName];
                updated = true;
            }
            else if (!string.IsNullOrEmpty(componentConfig.UserSettings.Schema))
            {
                var assemblyInfo = assemblyQualifiedName.Split(',');
                var keysFound = userSettingsContainer.List.Keys.Where(aqn => aqn.Split(',')[0].Equals(assemblyInfo[0], StringComparison.InvariantCulture)).ToList();
                if (keysFound.Any())
                {
                    foreach (var key in keysFound)
                    {
                        userSettingsContainer.List[assemblyQualifiedName] = userSettingsContainer.List[key];
                        componentConfig.UserSettings = userSettingsContainer.List[key];
                        userSettingsContainer.List.Remove(key);
                    }
                }
                else
                {
                    var newAssemblyQualifiedName = componentConfig.UserSettings.GetType().AssemblyQualifiedName;
                    if (!string.IsNullOrEmpty(newAssemblyQualifiedName))
                    {
                        userSettingsContainer.List.Add(newAssemblyQualifiedName, componentConfig.UserSettings);
                    }
                }

                updated = true;
            }
            else if (componentConfig.UserSettings.GetType().FullName != typeof(EmptyJsonConfig).FullName)
            {
                if (logger != null)
                {
                    logger.LogError("Cannot load user settings without a schema. Type: {componentConfigFullName}", componentConfig.UserSettings.GetType().FullName);
                }
                else
                {
                    Console.WriteLine("Cannot load user settings without a schema. Type: {0}", componentConfig.UserSettings.GetType().FullName);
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

            foreach (var item in this.DevConfigContainer?.List ?? ImmutableDictionary<string, IJsonConfig>.Empty)
            {
                devConfigSchemaList.Add(item.Key, item.Value.Schema);
            }

            return devConfigSchemaList;
        }

        /// <inheritdoc/>
        public TConcreteType? GetModule<TConcreteType>()
            where TConcreteType : class, IModule
        {
            var module = this.Container.GetAllInstances<IModule>().FirstOrDefault(m => typeof(TConcreteType).IsAssignableFrom(m.GetType()));
            return module is null ? null : (TConcreteType)module;
        }

        /// <inheritdoc/>
        public TConcreteType? GetPlugin<TConcreteType>()
            where TConcreteType : class, IPlugin
        {
            var plugin = this.Container.GetAllInstances<IPlugin>().FirstOrDefault(p => typeof(TConcreteType).IsAssignableFrom(p.GetType()));
            return plugin is null ? null : (TConcreteType)plugin;
        }

        /// <inheritdoc/>
        public IDictionary<string, string> GetUserSettingsSchemaList()
        {
            if (this.UserSettingsContainer == null)
            {
                return ImmutableDictionary<string, string>.Empty;
            }
 
            return this.UserSettingsContainer.List.ToDictionary(item => item.Key, item => item.Value.Schema);
        }

        /// <inheritdoc/>
        public void Init()
        {
            if (this.IsInitialized)
            {
                return;
            }

            this.IsInitialized = true;
            this.Logger.LogTrace(" ==== Initialising Application ==== ");

            this.Logger.LogTrace(" ==== Building Modules ==== ");
            ((List<IModule>)this.ScannedModules).AddRange(this.Container.GetAllInstances<IModule>());
            this.Logger.LogDebug(" -- Scanned modules: {count}", this.ScannedModules.Count);
            ((List<IPlugin>)this.ScannedPlugins).AddRange(this.Container.GetAllInstances<IPlugin>());
            this.Logger.LogDebug(" -- Scanned plugins: {count}", this.ScannedPlugins.Count);

            Task.Run(() =>
            {
                try
                {
                    this.InitConfig();
                    this.InitModules();
                    this.OnInit();
                }
                catch (Exception e)
                {
                    this.Logger.LogError(e, "An exception occurred during the initialization of the application.: {message}", e.Message);
                    throw;
                }
                finally
                {
                    this.initializationEvent.Set();
                }
            });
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
                    this.Logger.LogInformation("{message}", message);
                    break;
                case NotificationType.Success:
                    this.Logger.LogInformation("{message}", message);
                    break;
                case NotificationType.Warning:
                    this.Logger.LogWarning("{message}", message);
                    break;
            }
        }

        /// <inheritdoc/>
        public void WaitForInitialization()
        {
            this.initializationEvent.WaitOne();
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
        protected void InitConfig()
        {
            this.InitDevConfig();
            this.InitUserSettings();
        }

        /// <summary>
        /// Initializes the dev config file and list for application,
        /// modules and plugins.
        /// </summary>
        protected void InitDevConfig()
        {
            this.Logger.LogTrace(" -- Initialising Dev Config");

            Directory.CreateDirectory(Constants.ConfigFolder);

            var fileName = $@"{Constants.ConfigFolder}\{Constants.ApplicationDevConfigFileName}";

            if (!File.Exists(fileName))
            {
                this.Logger.LogTrace("File: {fileName} does not exist. Creating new file.", fileName);
                using var stream = File.Create(fileName);
            }

            var devConfigString = string.Empty;
            using (var stream = File.OpenRead(fileName))
            using (var reader = new StreamReader(stream))
            {
                devConfigString = reader.ReadToEnd();
            }

            if (string.IsNullOrEmpty(devConfigString))
            {
                this.Logger.LogTrace("File: {fileName} is empty. Generating default config.", fileName);
                this.DevConfigContainer = new ConfigContainer();
            }
            else
            {
                this.DevConfigContainer = JsonConvert.DeserializeObject<ConfigContainer>(devConfigString) ?? new ConfigContainer();
            }

            // TODO: Handle version changes
            var assemblyQualifiedName = this.ComponentConfig.DevConfig.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureDevConfig(assemblyQualifiedName, this.DevConfigContainer, this.ComponentConfig, this.DevConfig_ConfigUpdated);
            }

            foreach (var module in this.ScannedModules)
            {
                assemblyQualifiedName = module.ComponentConfig.DevConfig.GetType().AssemblyQualifiedName;
                if (!string.IsNullOrEmpty(assemblyQualifiedName))
                {
                    ConfigureDevConfig(assemblyQualifiedName, this.DevConfigContainer, module.ComponentConfig, this.DevConfig_ConfigUpdated);
                }
            }

            foreach (var plugin in this.ScannedPlugins)
            {
                assemblyQualifiedName = plugin.ComponentConfig.DevConfig.GetType().AssemblyQualifiedName;
                if (!string.IsNullOrEmpty(assemblyQualifiedName))
                {
                    ConfigureDevConfig(assemblyQualifiedName, this.DevConfigContainer, plugin.ComponentConfig, this.DevConfig_ConfigUpdated);
                }
            }

            this.UpdateConfigFile(fileName, this.DevConfigContainer);
        }

        /// <summary>
        /// Initializes the user config file and list for application,
        /// modules and plugins.
        /// </summary>
        protected void InitUserSettings()
        {
            this.Logger.LogTrace(" -- Initialising User Settings");

            Directory.CreateDirectory(Constants.ConfigFolder);

            var fileName = $@"{Constants.ConfigFolder}\{Constants.ApplicationUserSettingsFileName}";

            if (!File.Exists(fileName))
            {
                this.Logger.LogTrace("File: {fileName} does not exist. Creating new file.", fileName);
                using var stream = File.Create(fileName);
            }

            var userSettingsString = string.Empty;
            using (var stream = File.OpenRead(fileName))
            using (var reader = new StreamReader(stream))
            {
                userSettingsString = reader.ReadToEnd();
            }

            if (string.IsNullOrEmpty(userSettingsString))
            {
                this.Logger.LogTrace("File: {fileName} is empty. Generating default config.", fileName);
                this.UserSettingsContainer = new ConfigContainer();
            }
            else
            {
                this.UserSettingsContainer = JsonConvert.DeserializeObject<ConfigContainer>(userSettingsString) ?? new ConfigContainer();
            }

            // TODO: Handle version changes
            var assemblyQualifiedName = this.ComponentConfig.UserSettings.GetType().AssemblyQualifiedName;
            if (!string.IsNullOrEmpty(assemblyQualifiedName))
            {
                ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsContainer, this.ComponentConfig, this.UserSettings_ConfigUpdated, this.Logger);
            }

            foreach (var module in this.ScannedModules)
            {
                assemblyQualifiedName = module.ComponentConfig.UserSettings.GetType().AssemblyQualifiedName;
                if (!string.IsNullOrEmpty(assemblyQualifiedName))
                {
                    ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsContainer, module.ComponentConfig, this.UserSettings_ConfigUpdated, this.Logger);
                }
            }

            foreach (var plugin in this.ScannedPlugins)
            {
                assemblyQualifiedName = plugin.ComponentConfig.UserSettings.GetType().AssemblyQualifiedName;
                if (!string.IsNullOrEmpty(assemblyQualifiedName))
                {
                    ConfigureUserSettings(assemblyQualifiedName, this.UserSettingsContainer, plugin.ComponentConfig, this.UserSettings_ConfigUpdated, this.Logger);
                }
            }

            this.UpdateConfigFile(fileName, this.UserSettingsContainer);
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
        /// Checks for conflicts and lists all non-conflicting modules in
        /// <see cref="LoadedModules"/>.
        /// </summary>
        protected void InitModules()
        {
            this.Logger.LogTrace(" ==== Initializing Modules ==== ");
            if (!this.ScannedModules.Any())
            {
                this.Logger.LogWarning("No modules were scanned!");
                return;
            }

            foreach (var module in this.ScannedModules)
            {
                if (!this.CheckModuleForConflicts(module))
                {
                    try
                    {
                        this.Logger.LogTrace(" -- Initializing Module: {module}", module.Name);

                        this.InitModule(module);
                    }
                    catch (Exception e)
                    {
                        this.FailedModules.Add(module);
                        this.Logger.LogError(e, "{message}", e.Message);
                    }
                }
                else
                {
                    this.ConflictedModules.Add(module);
                    this.Logger.LogError(" xx Cannot load '{module}' due to conflicts", module.Name);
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
        /// <param name="configContainer">The config container object.</param>
        protected void UpdateConfigFile(string fileName, IConfigContainer configContainer)
        {
            try
            {
                File.WriteAllText(fileName, string.Empty);

                using var stream = File.OpenWrite(fileName);
                using var writer = new StreamWriter(stream);
                this.Logger.LogTrace("Updating config in file: {fileName}", fileName);
                writer.WriteLine(JsonConvert.SerializeObject(
                    configContainer,
                    Formatting.Indented,
                    new JsonSerializerSettings
                    {
                        ReferenceLoopHandling = ReferenceLoopHandling.Serialize,
                    }));
            }
            catch (UnauthorizedAccessException e)
            {
                this.Logger.LogError(e, "Unable to access file: {fileName}", fileName);
            }
            catch (ArgumentException e)
            {
                this.Logger.LogError(e, "Argument exception for file path: {fileName}", fileName);
            }
            catch (PathTooLongException e)
            {
                this.Logger.LogError(e, "Unable to access config file: {fileName}, path too long. Consider moving the base folder of the application closer to the drive.", fileName);
            }
            catch (DirectoryNotFoundException e)
            {
                this.Logger.LogError(e, "Directory not found for the file path: {fileName}. Please check if all folders in the path exist.", fileName);
            }
            catch (NotSupportedException e)
            {
                this.Logger.LogError(e, "Cannot access config file: {fileName}. NotSupportedException.", fileName);
            }
            catch (JsonSerializationException e)
            {
                this.Logger.LogError(e, "Unable to serialize configuration. Possible module/plugin version mismatch.");
            }
        }

        private void DevConfig_ConfigUpdated(object? sender, ConfigUpdatedEventArgs eventArgs)
        {
            if (this.DevConfigContainer == null)
            {
                return;
            }

            if (this.DevConfigContainerUpdated != null)
            {
                foreach (EventHandler<ConfigContainterUpdatedEventArgs> subscriber in this.DevConfigContainerUpdated.GetInvocationList())
                {
                    Task.Run(() =>
                    {
                        try
                        {
                            subscriber.Invoke(this, new ConfigContainterUpdatedEventArgs(this.DevConfigContainer));
                        }
                        catch (Exception e)
                        {
                            this.Logger.LogError(e, "{message}", e.Message);
                            throw;
                        }
                    });
                }
            }

            this.UpdateConfigFile(@"Config\dev-config.json", this.DevConfigContainer);
        }

        private void UserSettings_ConfigUpdated(object? sender, ConfigUpdatedEventArgs eventArgs)
        {
            if (this.UserSettingsContainer == null)
            {
                return;
            }

            if (this.UserSettingsContainerUpdated != null)
            {
                foreach (EventHandler<ConfigContainterUpdatedEventArgs> subscriber in this.UserSettingsContainerUpdated.GetInvocationList())
                {
                    Task.Run(() =>
                    {
                        try
                        {
                            subscriber.Invoke(this, new ConfigContainterUpdatedEventArgs(this.UserSettingsContainer));
                        }
                        catch (Exception e)
                        {
                            this.Logger.LogError(e, "{message}", e.Message);
                            throw;
                        }
                    });
                }
            }

            this.UpdateConfigFile(@"Config\user-settings.json", this.UserSettingsContainer);
        }
    }
}
