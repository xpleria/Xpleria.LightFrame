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
/// The abstract class for a plugin.
/// </summary>
public abstract class ConsolePlugin : IPlugin
{
    private bool isInitialized;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsolePlugin"/> class.
    /// </summary>
    /// <param name="pluginName">The name of the plugin.</param>
    /// <param name="applicationContainer">The IoC container of the application.</param>
    /// <param name="logger">The logging service.</param>
    public ConsolePlugin(string pluginName, IServiceProvider applicationContainer, ILogger<ConsolePlugin> logger)
    {
        if (string.IsNullOrEmpty(pluginName))
        {
            throw new ArgumentException("Plugin name cannot be null or empty.", nameof(pluginName));
        }

        this.Name = pluginName;
        this.ApplicationContext = applicationContainer.GetRequiredService<IApplicationContext>();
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
    protected IServiceProvider? Container { get; private set; }

    /// <inheritdoc/>
    public virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public bool Disable()
    {
        this.IsEnabled = false;

        if (!this.OnDisable())
        {
            this.Logger.LogError("Plugin {plugin} could not be disabled successfully.", this.Name);
            return false;
        }

        return true;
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
    public bool Enable()
    {
        this.IsEnabled = true;

        if (!this.OnEnable())
        {
            this.Logger.LogError("Plugin {plugin} could not be enabled successfully.", this.Name);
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
    public void Init()
    {
        if (this.isInitialized)
        {
            this.Logger.LogError("Plugin has already been initialized: {name}", this.Name);
            return;
        }

        if (this.Container is null)
        {
            throw new InvalidOperationException("Cannot init plugin before setting container. Container is null.");
        }

        this.Logger.LogTrace("Initialising Plugin: {name}", this.Name);
        this.OnInit();
        this.isInitialized = true;
    }

    /// <inheritdoc/>
    public async Task InitAsync(CancellationToken cancellationToken = default)
    {
        if (this.isInitialized)
        {
            this.Logger.LogError("Plugin has already been initialized: {name}", this.Name);
            return;
        }

        if (this.Container is null)
        {
            throw new InvalidOperationException("Cannot init plugin before setting container. Container is null.");
        }

        this.Logger.LogTrace("Initialising Plugin: {name}", this.Name);
        await this.OnInitAsync(cancellationToken).ConfigureAwait(false);
        this.isInitialized = true;
    }

    /// <inheritdoc/>
    public void SetServiceProvider(IServiceProvider moduleContainer)
    {
        if (this.Container is not null)
        {
            throw new InvalidOperationException("Module container has already been set.");
        }

        this.Container = moduleContainer;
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
    /// Asynchronous counterpart of <see cref="OnDisable"/>. The default implementation calls
    /// <see cref="OnDisable"/>; override this instead for real asynchronous teardown (closing
    /// connections, stopping background workers, and so on).
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns when the disabling the plugin was successful.</returns>
    protected virtual Task<bool> OnDisableAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(this.OnDisable());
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
    /// Asynchronous counterpart of <see cref="OnEnable"/>. The default implementation calls
    /// <see cref="OnEnable"/>; override this instead for real asynchronous set-up.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns when the enabling the plugin was successful.</returns>
    protected virtual Task<bool> OnEnableAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(this.OnEnable());
    }

    /// <summary>
    /// This method is called when the plugin is being initialized.
    /// </summary>
    protected virtual void OnInit()
    {
    }

    /// <summary>
    /// Asynchronous counterpart of <see cref="OnInit"/>. The default implementation calls
    /// <see cref="OnInit"/>; override this instead for real asynchronous initialization.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    protected virtual Task OnInitAsync(CancellationToken cancellationToken = default)
    {
        this.OnInit();
        return Task.CompletedTask;
    }
}
