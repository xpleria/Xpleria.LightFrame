// -------------------------------------------------------------------------------
// <copyright file="ConsolePlugin.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using AutoMapper;
    using Lamar;
    using Microsoft.Extensions.Logging;
    using Xpleria.App.Config;

    /// <summary>
    /// The abstract class for a plugin.
    /// </summary>
    public abstract class ConsolePlugin : IPlugin
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ConsolePlugin"/> class.
        /// </summary>
        /// <param name="pluginName">The name of the plugin.</param>
        /// <param name="applicationContainer">The IoC container of the application.</param>
        /// <param name="logger">The logging service.</param>
        public ConsolePlugin(string pluginName, IContainer applicationContainer, ILogger<ConsolePlugin> logger)
        {
            if (string.IsNullOrEmpty(pluginName))
            {
                throw new System.ArgumentException("Plugin name cannot be null or empty.", nameof(pluginName));
            }

            this.Name = pluginName;
            this.ApplicationContext = applicationContainer.GetInstance<IApplicationContext>();
            this.Logger = logger;
        }

        /// <inheritdoc/>
        public virtual bool IsEnabled { get; protected set; }

        /// <inheritdoc/>
        public virtual IComponentConfig ComponentConfig { get; protected set; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

        /// <inheritdoc/>
        public ComponentType ComponentType => ComponentType.Plugin;

        /// <inheritdoc/>
        public string Icon { get; set; } = string.Empty;

        /// <inheritdoc/>
        public string Name { get; }

        /// <summary>
        /// Gets the application context.
        /// </summary>
        protected IApplicationContext ApplicationContext { get; }

        /// <summary>
        /// Gets the logging service.
        /// </summary>
        protected ILogger Logger { get; }

        /// <summary>
        /// Gets the IoC container of the module.
        /// </summary>
        protected IContainer? Container { get; private set; }

        /// <inheritdoc/>
        public virtual void ConfigureContainer(ServiceRegistry services)
        {
        }

        /// <inheritdoc/>
        public virtual void ConfigureMapper(IMapperConfigurationExpression config)
        {
        }

        /// <inheritdoc/>
        public bool Disable()
        {
            this.IsEnabled = false;

            if (!this.OnDisable())
            {
                this.Logger.LogError($"Plugin {this.Name} could not be disabled successfully.");
                return false;
            }

            return true;
        }

        /// <inheritdoc/>
        public bool Enable()
        {
            this.IsEnabled = true;

            if (!this.OnEnable())
            {
                this.Logger.LogError($"Plugin {this.Name} could not be enabled successfully.");
                return false;
            }

            return true;
        }

        /// <inheritdoc/>
        public void Init(IContainer moduleContainer)
        {
            this.Logger.LogTrace("Initialising Plugin: {name}", this.Name);
            this.Container = moduleContainer;
            this.OnInit();
        }

        /// <summary>
        /// This method is called when the plugin is to be disabled.
        /// </summary>
        /// <returns>Returns when the disabling the plugin was successful.</returns>
        protected virtual bool OnDisable()
        {
            return true;
        }

        /// <summary>
        /// This method is called when the plugin is enabled.
        /// </summary>
        /// <returns>Returns when the enabling the plugin was successful.</returns>
        protected virtual bool OnEnable()
        {
            return true;
        }

        /// <summary>
        /// This method is called when the plugin is being initialized.
        /// </summary>
        protected virtual void OnInit()
        {
        }
    }
}
