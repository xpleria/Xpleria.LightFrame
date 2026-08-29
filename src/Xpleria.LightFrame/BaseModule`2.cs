// -------------------------------------------------------------------------------
// <copyright file="BaseModule`2.cs" company="Xpleria.com">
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

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TComponent">The interface to be implemented by the module's components.</typeparam>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
public abstract class BaseModule<TComponent, TPlugin>(string moduleName, IServiceProvider applicationServiceProvider, ILogger<BaseModule<TComponent, TPlugin>> logger)
    : BaseModule<TComponent>(moduleName, applicationServiceProvider, logger), IModule<TComponent, TPlugin>
    where TComponent : IComponent
    where TPlugin : IPlugin
{
    /// <summary>
    /// Gets the list of plugins that weren't loaded due to conflicts.
    /// </summary>
    protected IList<TPlugin> ConflictedPluginsList { get; } = [];

    /// <summary>
    /// Gets the list of plugins that failed to load.
    /// </summary>
    protected IList<TPlugin> FailedPluginsList { get; } = [];

    /// <summary>
    /// Gets the list of loaded plugins.
    /// </summary>
    protected IList<TPlugin> LoadedPluginsList { get; } = [];

    /// <summary>
    /// Gets the list of plugins that were scanned.
    /// </summary>
    protected IList<TPlugin> ScannedPluginsList { get; } = [];

    /// <inheritdoc/>
    public async Task<bool> DisablePluginsAsync()
    {
        var succeeded = true;
        foreach (var plugin in this.LoadedPluginsList)
        {
            this.ApplicationContext.CancellationToken.ThrowIfCancellationRequested();

            try
            {
                if (!await plugin.DisableAsync(this.ApplicationContext.CancellationToken).ConfigureAwait(false))
                {
                    succeeded = false;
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

        return succeeded;
    }

    /// <inheritdoc/>
    public IList<TPlugin> GetLoadedPlugins() => [.. this.LoadedPluginsList.OfType<TPlugin>()];

    /// <inheritdoc/>
    public sealed override async Task InitAsync(CancellationToken cancellationToken = default)
    {
        if (this.IsInitialized)
        {
            this.OnAlreadyInitialized();
            return;
        }

        await this.OnBeforeInitAsync(cancellationToken).ConfigureAwait(false);

        this.ConfigureModule();

        this.LoadAllPlugins();
        this.LoadAllComponents();

        await this.OnStartHostAsync(cancellationToken).ConfigureAwait(false);

        if (this.ServiceProvider is null)
        {
            throw new InvalidOperationException("Cannot init module before setting service provider. Service provider is null.");
        }

        this.SetPluginServiceProviders();
        this.SetComponentServiceProviders();

        await this.OnInitAsync(cancellationToken).ConfigureAwait(false);

        await this.InitComponentsAsync(cancellationToken).ConfigureAwait(false);
        await this.InitPluginsAsync(cancellationToken).ConfigureAwait(false);

        this.CompleteInitialization();
    }

    /// <inheritdoc/>
    public sealed override async Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
        await base.ShutdownAsync(cancellationToken).ConfigureAwait(false);

        foreach (var plugin in this.LoadedPluginsList.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await plugin.DisableAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when disabling plugin '{name}': {message}", plugin.Name, e.Message);
                }

                this.LoadedPluginsList.Remove(plugin);
                this.FailedPluginsList.Add(plugin);
            }
        }
    }

    /// <summary>
    /// Override this method to configure the plugins.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="plugin">A plugin of the module.</param>
    protected virtual void ConfigurePlugin(IServiceCollection services, TPlugin plugin)
    {
    }

    /// <summary>
    /// Configures module-specific settings before components and plugins are loaded.
    /// </summary>
    protected virtual void ConfigureModule()
    {
    }

    /// <summary>
    /// Configures AutoMapper, Logging and configure Plugin services using
    /// <see cref="IPlugin.ConfigureServices(IServiceCollection)"/>.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected override void ConfigureBaseServices(IServiceCollection services)
    {
        base.ConfigureBaseServices(services);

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
                    this.Logger.LogError(e, "An exception occurred when configuring service collection in plugin '{name}': {message}", plugin.Name, e.Message);
                }

                this.LoadedPluginsList.Remove(plugin);
                this.FailedPluginsList.Add(plugin);
                throw;
            }
        }
    }

    /// <summary>
    /// Asynchronously initializes each loaded plugin by calling <see cref="IElement.InitAsync(CancellationToken)"/>.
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
    /// Returns the list of conflicting plugins.
    /// </summary>
    /// <param name="plugin">The plugin to be checked.</param>
    /// <returns>The list of conflicting plugins.</returns>
    protected virtual IEnumerable<TPlugin> IsPluginConflicted(TPlugin plugin) => [];

    /// <summary>
    /// Starts or creates the host backing this module.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel host start-up.</param>
    /// <returns>A task that completes once the module has a service provider.</returns>
    protected virtual Task OnStartHostAsync(CancellationToken cancellationToken = default)
    {
        var services = new ServiceCollection();

        this.ConfigureBaseServices(services);
        this.ConfigureServices(services);
        this.ServiceProvider = services.BuildServiceProvider();

        return Task.CompletedTask;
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
    /// Enables the plugin and adds it to the list of loaded plugins.
    /// </summary>
    /// <param name="plugin">The plugin to be set up.</param>
    protected void SetUpPlugin(TPlugin plugin)
    {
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

    /// <summary>
    /// Calls the <see cref="IPlugin.SetServiceProvider(IServiceProvider)"/> method.
    /// </summary>
    protected virtual void SetPluginServiceProviders()
    {
        if (this.ServiceProvider is null)
        {
            throw new InvalidOperationException("Cannot set service provider in plugins if service provider is null.");
        }

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Setting service provider Plugins of Module: {name}", this.Name);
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
                    this.Logger.LogError(e, "An exception occurred when setting the service provider of plugin '{name}': {message}", plugin.Name, e.Message);
                }

                this.LoadedPluginsList.Remove(plugin);
                this.FailedPluginsList.Add(plugin);
            }
        }
    }
}
