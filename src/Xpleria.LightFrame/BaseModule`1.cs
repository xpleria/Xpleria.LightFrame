// -------------------------------------------------------------------------------
// <copyright file="BaseModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mono.Options;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Enums;

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
public abstract class BaseModule<TPlugin> : IModule
    where TPlugin : IPlugin
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseModule{TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    public BaseModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<BaseModule<TPlugin>> logger)
    {
        if (string.IsNullOrEmpty(moduleName))
        {
            throw new ArgumentException("Module name cannot be null or empty.", nameof(moduleName));
        }

        this.Name = moduleName;

        this.Logger = logger;
        this.ApplicationContext = applicationServiceProvider.GetRequiredService<IApplicationContext>();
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

    /// <inheritdoc/>
    public virtual OptionSet CommandLineOptions { get; protected set; } = [];

    /// <summary>
    /// Gets the application context that holds the application IoC container.
    /// </summary>
    protected IApplicationContext ApplicationContext { get; }

    /// <summary>
    /// Gets the list of plugins that weren't loaded due to conflicts.
    /// </summary>
    protected IList<TPlugin> ConflictedPluginsList { get; } = [];

    /// <summary>
    /// Gets or sets the module IServiceProvider.
    /// </summary>
    protected IServiceProvider? ServiceProvider { get; set; }

    /// <summary>
    /// Gets the list of plugins that failed to load.
    /// </summary>
    protected IList<TPlugin> FailedPluginsList { get; } = [];

    /// <summary>
    /// Gets the list of loaded plugins.
    /// </summary>
    protected IList<TPlugin> LoadedPluginsList { get; } = [];

    /// <summary>
    /// Gets the logging service.
    /// </summary>
    protected ILogger Logger { get; }

    /// <summary>
    /// Gets the list of plugins that were scanned.
    /// </summary>
    protected IList<TPlugin> ScannedPluginsList { get; } = [];

    /// <inheritdoc/>
    public bool Disable()
    {
        if (!this.OnDisable())
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError("Module {module} could not be successfully disabled.", this.Name);
            }

            return false;
        }

        foreach (var plugin in this.LoadedPluginsList)
        {
            try
            {
                if (!plugin.Disable())
                {
                    if (this.Logger.IsEnabled(LogLevel.Warning))
                    {
                        this.Logger.LogWarning("Plugin {plugin} could not be successfully disabled.", plugin.Name);
                    }
                }
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when disabling plugin '{name}': {message}", plugin.Name, e.Message);
                }

                throw;
            }
        }

        this.IsEnabled = false;

        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> DisableAsync(CancellationToken cancellationToken = default)
    {
        if (!await this.OnDisableAsync(cancellationToken).ConfigureAwait(false))
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError("Module {module} could not be successfully disabled.", this.Name);
            }

            return false;
        }

        foreach (var plugin in this.LoadedPluginsList)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (!await plugin.DisableAsync(cancellationToken).ConfigureAwait(false))
                {
                    if (this.Logger.IsEnabled(LogLevel.Warning))
                    {
                        this.Logger.LogWarning("Plugin {plugin} could not be successfully disabled.", plugin.Name);
                    }
                }
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when disabling plugin '{name}': {message}", plugin.Name, e.Message);
                }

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
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError("Module {module} could not be successfully enabled.", this.Name);
            }

            return false;
        }

        foreach (var plugin in this.LoadedPluginsList)
        {
            try
            {
                if (!plugin.Enable())
                {
                    if (this.Logger.IsEnabled(LogLevel.Warning))
                    {
                        this.Logger.LogWarning("Plugin {plugin} could not be successfully enabled.", plugin.Name);
                    }
                }
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when enabling plugin '{name}': {message}", plugin.Name, e.Message);
                }

                throw;
            }
        }

        this.IsEnabled = true;

        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> EnableAsync(CancellationToken cancellationToken = default)
    {
        if (!await this.OnEnableAsync(cancellationToken).ConfigureAwait(false))
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError("Module {module} could not be successfully enabled.", this.Name);
            }

            return false;
        }

        foreach (var plugin in this.LoadedPluginsList)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (!await plugin.EnableAsync(cancellationToken).ConfigureAwait(false))
                {
                    if (this.Logger.IsEnabled(LogLevel.Warning))
                    {
                        this.Logger.LogWarning("Plugin {plugin} could not be successfully enabled.", plugin.Name);
                    }
                }
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when enabling plugin '{name}': {message}", plugin.Name, e.Message);
                }

                throw;
            }
        }

        this.IsEnabled = true;

        return true;
    }

    /// <inheritdoc/>
    public IList<IPlugin> GetLoadedPlugins()
    {
        return [.. this.LoadedPluginsList.OfType<IPlugin>()]; // Return a copy of the list
    }

    /// <summary>
    /// The init method initiates the loading of the plugins and
    /// calls the <see cref="ConfigureServices"/> of the module
    /// and the loaded plugins. It will be called by the
    /// application at the end of application configuration.
    /// </summary>
    public abstract void Init();

    /// <summary>
    /// Asynchronously initializes the module.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once the module has finished initializing.</returns>
    /// <remarks>
    /// The default implementation delegates to the synchronous <see cref="Init"/> so that
    /// <see cref="ConsoleModule{TPlugin}"/> and friends keep
    /// working unmodified. Module base classes that spin up a real host (web, cloud, self-host)
    /// should override this member to await start-up instead of blocking on a
    /// <c>ManualResetEvent</c>, which is where the real payoff of going async lives.
    /// </remarks>
    public virtual Task InitAsync(CancellationToken cancellationToken = default)
    {
        this.Init();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Adds logging dependency.
    /// </summary>
    /// <param name="services">The service registry of the container.</param>
    protected virtual void AddLogging(IServiceCollection services) => DefaultConfiguration.AddLogging(services);

    /// <summary>
    /// Configures services for the module. Override this
    /// method to add services to the IServiceCollection.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <summary>
    /// Configures AutoMapper, Logging and configure Plugin services using
    /// <see cref="IPlugin.ConfigureServices(IServiceCollection)"/>.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected void ConfigureBaseServices(IServiceCollection services)
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Configuring services for Module: {module}", this.Name);
        }

        services.AddSingleton(this.ApplicationContext);

        this.AddLogging(services);

        if (this.Logger.IsEnabled(LogLevel.Information))
        {
            this.Logger.LogInformation("Loaded plugins count: {count}", this.LoadedPluginsList.Count);
        }

        foreach (var plugin in this.LoadedPluginsList.ToList())
        {
            try
            {
                this.ConfigurePlugin(services, plugin);
                plugin.ConfigureServices(services);
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when configuring container in plugin '{name}': {message}", plugin.Name, e.Message);
                }

                this.LoadedPluginsList.Remove(plugin);
                this.FailedPluginsList.Add(plugin);
                throw;
            }
        }
    }

    /// <summary>
    /// Override this method to configure the plugins.
    /// </summary>
    /// <param name="services">The service registry of the container.</param>
    /// <param name="plugin">A plugin of the module.</param>
    protected virtual void ConfigurePlugin(IServiceCollection services, TPlugin plugin)
    {
    }

    /// <summary>
    /// Returns the list of conflicting plugins.
    /// </summary>
    /// <param name="plugin">The plugin to be checked.</param>
    /// <returns>The list of conflicting plugins.</returns>
    protected virtual IEnumerable<TPlugin> IsPluginConflicted(TPlugin plugin)
    {
        return [];
    }

    /// <summary>
    /// Loads all the plugins associated with the module.
    /// </summary>
    protected void LoadAllPlugins()
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" ==== Loading Plugins for: {name} ==== ", this.Name);
        }

        ((List<TPlugin>)this.ScannedPluginsList).AddRange(this.ApplicationContext.ServiceProvider.GetServices<IPlugin>().OfType<TPlugin>());
        foreach (var plugin in this.ScannedPluginsList)
        {
            this.SetUpPlugin(plugin);
        }
    }

    /// <summary>
    /// Calls the <see cref="IPlugin.SetServiceProvider(IServiceProvider)"/> method.
    /// </summary>
    protected virtual void InitPlugins()
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Initialising Plugins of Module: {name}", this.Name);
        }

        foreach (var plugin in this.LoadedPluginsList.ToList())
        {
            try
            {
                plugin.Init();
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when initialising plugin '{name}': {message}", plugin.Name, e.Message);
                }

                this.LoadedPluginsList.Remove(plugin);
                this.FailedPluginsList.Add(plugin);
            }
        }
    }

    /// <summary>
    /// Asynchronously initializes each loaded plugin by calling <see cref="IComponent.InitAsync(CancellationToken)"/>.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation between plugins.</param>
    /// <returns>A task that completes once every loaded plugin has been initialized.</returns>
    protected virtual async Task InitPluginsAsync(CancellationToken cancellationToken = default)
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Initialising Plugins of Module: {name}", this.Name);
        }

        foreach (var plugin in this.LoadedPluginsList.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await plugin.InitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when initialising plugin '{name}': {message}", plugin.Name, e.Message);
                }

                this.LoadedPluginsList.Remove(plugin);
                this.FailedPluginsList.Add(plugin);
            }
        }
    }

    /// <summary>
    /// Calls the <see cref="IPlugin.SetServiceProvider(IServiceProvider)"/> method.
    /// </summary>
    protected virtual void SetPluginContainers()
    {
        if (this.ServiceProvider is null)
        {
            throw new InvalidOperationException("Cannot set container in plugins if container is null.");
        }

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Setting container Plugins of Module: {name}", this.Name);
        }

        foreach (var plugin in this.LoadedPluginsList.ToList())
        {
            try
            {
                plugin.SetServiceProvider(this.ServiceProvider);
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when setting the container of plugin '{name}': {message}", plugin.Name, e.Message);
                }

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
    /// Asynchronous counterpart of <see cref="OnDisable"/>, invoked by <see cref="DisableAsync"/>.
    /// The default implementation simply calls <see cref="OnDisable"/> so existing overrides of the
    /// sync hook keep working; override this instead for real asynchronous teardown.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns when the disabling the methods was successful.</returns>
    protected virtual Task<bool> OnDisableAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(this.OnDisable());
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
    /// Asynchronous counterpart of <see cref="OnEnable"/>, invoked by <see cref="EnableAsync"/>.
    /// The default implementation simply calls <see cref="OnEnable"/> so existing overrides of the
    /// sync hook keep working; override this instead for real asynchronous set-up.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns when the enabling the methods was successful.</returns>
    protected virtual Task<bool> OnEnableAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(this.OnEnable());
    }

    /// <summary>
    /// This method is called when the module is being initialized and after the
    /// internal initialization (WebHost/Container) has been completed.
    /// </summary>
    protected virtual void OnInit()
    {
    }

    /// <summary>
    /// Asynchronous counterpart of <see cref="OnInit"/>. The default implementation simply calls
    /// <see cref="OnInit"/>; override this instead for real asynchronous post-initialization work.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once post-initialization work has finished.</returns>
    protected virtual Task OnInitAsync(CancellationToken cancellationToken = default)
    {
        this.OnInit();
        return Task.CompletedTask;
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

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Setting up plugin: {name}", plugin.Name);
        }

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
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "An exception occurred when setting up user interface of '{name}': {message}", plugin.Name, e.Message);
            }

            throw;
        }
    }
}
