// -------------------------------------------------------------------------------
// <copyright file="BaseModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using AutoMapper;
    using Lamar;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Xpleria.App.Config;
    using Xpleria.App.DependencyInjection;

    /// <summary>
    /// The abstract class for an application module.
    /// </summary>
    /// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
    public abstract class BaseModule<TPlugin> : IModule
        where TPlugin : IPlugin
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="BaseModule{TPluginType}"/> class.
        /// </summary>
        /// <param name="moduleName">The name of the module.</param>
        /// <param name="logger">The logging service.</param>
        /// <param name="applicationContainer">The application's IoC Container.</param>
        public BaseModule(string moduleName, IContainer applicationContainer, ILogger<BaseModule<TPlugin>> logger)
        {
            if (string.IsNullOrEmpty(moduleName))
            {
                throw new ArgumentException("Module name cannot be null or empty.", nameof(moduleName));
            }

            if (applicationContainer is null)
            {
                throw new ArgumentNullException(nameof(applicationContainer));
            }

            this.Name = moduleName;

            this.Logger = logger;
            this.ApplicationContext = applicationContainer.GetInstance<IApplicationContext>();
        }

        /// <inheritdoc/>
        public bool IsEnabled { get; protected set; }

        /// <inheritdoc/>
        public virtual IComponentConfig ComponentConfig { get; protected set; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

        /// <inheritdoc/>
        public string Name { get; }

        /// <inheritdoc/>
        public ComponentType ComponentType => ComponentType.Module;

        /// <inheritdoc/>
        public string Icon => string.Empty;

        /// <summary>
        /// Gets the application context that holds the application IoC container.
        /// </summary>
        protected IApplicationContext ApplicationContext { get; }

        /// <summary>
        /// Gets the list of plugins that weren't loaded due to conflicts.
        /// </summary>
        protected IList<TPlugin> ConflictedPluginsList { get; } = new List<TPlugin>();

        /// <summary>
        /// Gets or sets the module container.
        /// </summary>
        protected IContainer? Container { get; set; }

        /// <summary>
        /// Gets the list of plugins that failed to load.
        /// </summary>
        protected IList<TPlugin> FailedPluginsList { get; } = new List<TPlugin>();

        /// <summary>
        /// Gets the list of loaded plugins.
        /// </summary>
        protected IList<TPlugin> LoadedPluginsList { get; } = new List<TPlugin>();

        /// <summary>
        /// Gets the logging service.
        /// </summary>
        protected ILogger Logger { get; }

        /// <summary>
        /// Gets or sets the AutoMapper configuration.
        /// </summary>
        protected MapperConfiguration? AutoMapperConfiguration { get; set; }

        /// <summary>
        /// Gets the list of plugins that were scanned.
        /// </summary>
        protected IList<TPlugin> ScannedPluginsList { get; } = new List<TPlugin>();

        /// <inheritdoc/>
        public bool Disable()
        {
            if (!this.OnDisable())
            {
                this.Logger.LogError("Module {module} could not be successfully disabled.", this.Name);
                return false;
            }

            foreach (var plugin in this.LoadedPluginsList)
            {
                try
                {
                    if (plugin.Disable())
                    {
                        this.Logger.LogWarning("Plugin {plugin} could not be successfully disabled.", plugin.Name);
                    }
                }
                catch (Exception e)
                {
                    this.Logger.LogError(e, "An exception occurred when disabling plugin '{name}': {message}", plugin.Name, e.Message);
                    throw;
                }
            }

            this.IsEnabled = false;

            return true;
        }

        /// <inheritdoc/>
        public bool Enable()
        {
            if (!this.OnEnable())
            {
                this.Logger.LogError("Module {module} could not be successfully enabled.", this.Name);
                return false;
            }

            foreach (var plugin in this.LoadedPluginsList)
            {
                try
                {
                    if (!plugin.Enable())
                    {
                        this.Logger.LogWarning("Plugin {plugin} could not be successfully enabled.", plugin.Name);
                    }
                }
                catch (Exception e)
                {
                    this.Logger.LogError(e, "An exception occurred when enabling plugin '{name}': {message}", plugin.Name, e.Message);
                    throw;
                }
            }

            this.IsEnabled = true;

            return true;
        }

        /// <inheritdoc/>
        public IList<IPlugin> GetLoadedPlugins()
        {
            return this.LoadedPluginsList.OfType<IPlugin>().ToList(); // Return a copy of the list
        }

        /// <summary>
        /// The init method initiates the loading of the plugins and
        /// calls the <see cref="ConfigureContainer"/> of the module
        /// and the loaded plugins. It will be called by the
        /// application at the end of application configuration.
        /// </summary>
        public abstract void Init();

        /// <summary>
        /// Adds logging dependancy.
        /// </summary>
        /// <param name="services">The service registry of the container.</param>
        protected virtual void AddLogging(ServiceRegistry services) => DefaultConfiguration.AddLogging(services);

        /// <summary>
        /// Configures the IoC container of the module. Override this
        /// method to configure the container.
        /// </summary>
        /// <param name="services">The service registry of the container.</param>
        protected virtual void ConfigureContainer(ServiceRegistry services)
        {
        }

        /// <summary>
        /// Configures AutoMapper, Lamar, Logging and configure Plugin services using
        /// <see cref="IPlugin.ConfigureContainer(ServiceRegistry)"/>.
        /// </summary>
        /// <param name="services">The service registry to configure.</param>
        protected void ConfigureBaseServices(ServiceRegistry services)
        {
            this.Logger.LogTrace(" -- Configuring container for Module: {module}", this.Name);

            this.AutoMapperConfiguration = new MapperConfiguration(config =>
            {
                this.ConfigureMapper(config);

                foreach (var plugin in this.LoadedPluginsList.ToList())
                {
                    try
                    {
                        plugin.ConfigureMapper(config);
                    }
                    catch (Exception e)
                    {
                        this.Logger.LogError(e, "An exception occurred when configuring the mapper for '{name}' plugin: {message}", plugin.Name, e.Message);
                        this.LoadedPluginsList.Remove(plugin);
                        this.FailedPluginsList.Add(plugin);
                    }
                }
            });

            services.AddSingleton(this.ApplicationContext);
            services.AddSingleton(this.AutoMapperConfiguration.CreateMapper());

            DefaultConfiguration.AddLamar(services);
            this.AddLogging(services);

            this.Logger.LogInformation("Loaded plugins count: {count}", this.LoadedPluginsList.Count);
            foreach (var plugin in this.LoadedPluginsList.ToList())
            {
                try
                {
                    this.ConfigurePlugin(services, plugin);
                    plugin.ConfigureContainer(services);
                }
                catch (Exception e)
                {
                    this.Logger.LogError(e, "An exception occurred when configuring container in plugin '{name}': {message}", plugin.Name, e.Message);
                    this.LoadedPluginsList.Remove(plugin);
                    this.FailedPluginsList.Add(plugin);
                    throw;
                }
            }
        }

        /// <summary>
        /// Configures the AutoMapper instance.
        /// </summary>
        /// <param name="config">The mapper configuration expression.</param>
        protected virtual void ConfigureMapper(IMapperConfigurationExpression config)
        {
        }

        /// <summary>
        /// Override this method to configure the plugins.
        /// </summary>
        /// <param name="services">The service registry of the container.</param>
        /// <param name="plugin">A plugin of the module.</param>
        protected virtual void ConfigurePlugin(ServiceRegistry services, TPlugin plugin)
        {
        }

        /// <summary>
        /// Returns the list of conflicting plugins.
        /// </summary>
        /// <param name="plugin">The plugin to be checked.</param>
        /// <returns>The list of conflicting plugins.</returns>
        protected virtual IEnumerable<TPlugin> IsPluginConflicted(TPlugin plugin)
        {
            return new List<TPlugin>();
        }

        /// <summary>
        /// Loads all the plugins associated with the module.
        /// </summary>
        protected void LoadAllPlugins()
        {
            this.Logger.LogTrace(" ==== Loading Plugins for: {name} ==== ", this.Name);

            ((List<TPlugin>)this.ScannedPluginsList).AddRange(this.ApplicationContext.Container.GetAllInstances<IPlugin>().OfType<TPlugin>());
            foreach (var plugin in this.ScannedPluginsList)
            {
                this.SetUpPlugin(plugin);
            }
        }

        /// <summary>
        /// Calls the <see cref="IPlugin.SetContainer(IContainer)"/> method.
        /// </summary>
        protected virtual void InitPlugins()
        {
            this.Logger.LogTrace(" -- Initialising Plugins of Module: {name}", this.Name);

            foreach (var plugin in this.LoadedPluginsList.ToList())
            {
                try
                {
                    plugin.Init();
                }
                catch (Exception e)
                {
                    this.Logger.LogError(e, "An exception occurred when initialising plugin '{name}': {message}", plugin.Name, e.Message);
                    this.LoadedPluginsList.Remove(plugin);
                    this.FailedPluginsList.Add(plugin);
                }
            }
        }

        /// <summary>
        /// Calls the <see cref="IPlugin.SetContainer(IContainer)"/> method.
        /// </summary>
        protected virtual void SetPluginContainers()
        {
            if (this.Container is null)
            {
                throw new InvalidOperationException("Cannot set container in plugins if container is null.");
            }

            this.Logger.LogTrace(" -- Setting container Plugins of Module: {name}", this.Name);

            foreach (var plugin in this.LoadedPluginsList.ToList())
            {
                try
                {
                    plugin.SetContainer(this.Container);
                }
                catch (Exception e)
                {
                    this.Logger.LogError(e, "An exception occurred when setting the container of plugin '{name}': {message}", plugin.Name, e.Message);
                    this.LoadedPluginsList.Remove(plugin);
                    this.FailedPluginsList.Add(plugin);
                }
            }
        }

        /// <summary>
        /// This method is called when the module is to be disabled.
        /// </summary>
        /// <returns>Returns when the disabling the methods was successful.</returns>
        protected virtual bool OnDisable()
        {
            return true;
        }

        /// <summary>
        /// This method is called when the module is to be enabled.
        /// </summary>
        /// <returns>Returns when the enabling the methods was successful.</returns>
        protected virtual bool OnEnable()
        {
            return true;
        }

        /// <summary>
        /// This method is called when the module is being initialized and after the
        /// internal intialization (WebHost/Container) has been completed.
        /// </summary>
        protected virtual void OnInit()
        {
        }

        /// <summary>
        /// Enables the plugin and adds it to the list of loaded plugins.
        /// </summary>
        /// <param name="plugin">The plugin to be set up.</param>
        protected void SetUpPlugin(TPlugin plugin)
        {
            if (plugin is null)
            {
                throw new ArgumentNullException(nameof(plugin));
            }

            this.Logger.LogTrace(" -- Setting up plugin: {name}", plugin.Name);

            try
            {
                if (this.IsPluginConflicted(plugin).Any())
                {
                    this.ConflictedPluginsList.Add(plugin);
                    return;
                }

                this.LoadedPluginsList.Add(plugin);
            }
            catch (Exception e)
            {
                this.FailedPluginsList.Add(plugin);
                this.Logger.LogError(e, "An exception occurred when setting up user interface of '{name}': {message}", plugin.Name, e.Message);
                throw;
            }
        }
    }
}
