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
    // Single-flight load state. The load task is cached once and every caller awaits the same
    // task; a faulted task stays cached, so a failed load aborts startup and is never retried
    // (a retry could duplicate entries in LoadedPluginsList/LoadedComponentsList).
#if NET9_0_OR_GREATER
    private readonly Lock loadGate = new();
#else
    private readonly object loadGate = new();
#endif
    private Task? loadTask;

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

    /// <summary>
    /// Gets a value indicating whether the load moment completed successfully for this module.
    /// </summary>
    public bool IsLoaded => this.loadTask?.IsCompletedSuccessfully == true;

    /// <summary>
    /// Runs the load step. Single-flight: the first caller creates the load task and everyone
    /// else awaits it — no bool race when <see cref="InitAsync"/> and <see cref="LoadAsync"/>
    /// overlap. A faulted task stays cached, so a failed load is never retried.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel <b>waiting</b> for the load. The
    /// shared load task itself is bound to the application context's lifetime token, never to the
    /// first caller's token — later callers share the load and must not observe its
    /// cancellation.</param>
    /// <returns>A task that completes once the module's load step has run to completion.</returns>
    public Task LoadAsync(CancellationToken cancellationToken = default)
    {
        // Single-flight: the first caller creates the task, everyone else awaits it. No bool race
        // when InitAsync and LoadAsync overlap. The shared task carries the application context's
        // lifetime token, NOT the first caller's (same contract as BaseApplication.LoadAsync): the
        // load outlives any one caller.
        lock (this.loadGate)
        {
            return this.loadTask ??= this.LoadCoreAsync(this.ApplicationContext.CancellationToken);
        }
    }

    /// <inheritdoc/>
    public sealed override async Task InitAsync(CancellationToken cancellationToken = default)
    {
        if (this.IsInitialized)
        {
            this.OnAlreadyInitialized();
            return;
        }

        // Self-load: no-op when the hosting spine already ran the load moment (the single-flight
        // task returns immediately), otherwise the load happens here exactly as before.
        await this.LoadAsync(cancellationToken).ConfigureAwait(false);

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
    /// The body of the load moment: <see cref="ConfigureModule"/>, then the
    /// plugin and component loads with their conflict resolution. Called once — through the
    /// single-flight <see cref="LoadAsync"/> — whether the load moment or
    /// <see cref="InitAsync"/> got there first.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the load.</param>
    /// <returns>A task that completes once the module's declarations are loaded.</returns>
    protected virtual async Task LoadCoreAsync(CancellationToken cancellationToken)
    {
        await this.OnBeforeInitAsync(cancellationToken).ConfigureAwait(false);

        this.ConfigureModule();

        this.LoadAllPlugins();
        this.LoadAllComponents();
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
