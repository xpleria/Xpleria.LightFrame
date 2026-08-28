// -------------------------------------------------------------------------------
// <copyright file="ConsolePlugin.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// The abstract class for a console plugin.
/// </summary>
public abstract class ConsolePlugin : IPlugin
{
    private bool isInitialized;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsolePlugin"/> class.
    /// </summary>
    /// <param name="pluginName">The name of the plugin.</param>
    /// <param name="applicationServiceProvider">The service provider of the application.</param>
    /// <param name="logger">The logging service.</param>
    public ConsolePlugin(string pluginName, IServiceProvider applicationServiceProvider, ILogger<ConsolePlugin> logger)
    {
        if (string.IsNullOrEmpty(pluginName))
        {
            throw new ArgumentException("Plugin name cannot be null or empty.", nameof(pluginName));
        }

        this.Name = pluginName;
        this.ApplicationContext = applicationServiceProvider.GetRequiredService<IApplicationContext>();
        this.Logger = logger;
    }

    /// <inheritdoc/>
    public virtual bool IsEnabled { get; protected set; }

    /// <inheritdoc/>
    public virtual IElementConfig ElementConfig { get; protected set; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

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
    /// Gets the IServiceProvider of the module.
    /// </summary>
    protected IServiceProvider? ServiceProvider { get; private set; }

    /// <inheritdoc/>
    public bool CanDisable() => true;

    /// <inheritdoc/>
    public bool CanEnable() => true;

    /// <inheritdoc/>
    public virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public async Task<bool> DisableAsync(CancellationToken cancellationToken = default)
    {
        this.IsEnabled = false;

        if (!await this.OnDisableAsync(cancellationToken).ConfigureAwait(false))
        {
            this.Logger.LogError("Plugin {plugin} could not be disabled successfully.", this.Name);
            return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> EnableAsync(CancellationToken cancellationToken = default)
    {
        this.IsEnabled = true;

        if (!await this.OnEnableAsync(cancellationToken).ConfigureAwait(false))
        {
            this.Logger.LogError("Plugin {plugin} could not be enabled successfully.", this.Name);
            return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public async Task InitAsync(CancellationToken cancellationToken = default)
    {
        if (this.isInitialized)
        {
            this.Logger.LogError("Plugin has already been initialized: {name}", this.Name);
            return;
        }

        if (this.ServiceProvider is null)
        {
            throw new InvalidOperationException("Cannot init plugin before setting service provider. Service provider is null.");
        }

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace("Initialising Plugin: {name}", this.Name);
        }

        await this.OnInitAsync(cancellationToken).ConfigureAwait(false);
        this.isInitialized = true;
    }

    /// <inheritdoc/>
    public void SetServiceProvider(IServiceProvider moduleServiceProvider)
    {
        if (this.ServiceProvider is not null)
        {
            throw new InvalidOperationException("Module service provider has already been set.");
        }

        this.ServiceProvider = moduleServiceProvider;
    }

    /// <summary>
    /// Override this instead for asynchronous teardown (closing connections, stopping background workers, and so on).
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns when the disabling the plugin was successful.</returns>
    protected virtual Task<bool> OnDisableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    /// <summary>
    /// Override this instead for asynchronous set-up.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns when the enabling the plugin was successful.</returns>
    protected virtual Task<bool> OnEnableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    /// <summary>
    /// Override this instead for asynchronous initialization.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    protected virtual Task OnInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
