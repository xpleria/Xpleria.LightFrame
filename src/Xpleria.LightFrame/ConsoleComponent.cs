// -------------------------------------------------------------------------------
// <copyright file="ConsoleComponent.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// The abstract class for a console component.
/// </summary>
public abstract class ConsoleComponent : IComponent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleComponent"/> class.
    /// </summary>
    /// <param name="componentName">The name of the component.</param>
    /// <param name="applicationServiceProvider">The service provider of the application.</param>
    /// <param name="logger">The logging service.</param>
    public ConsoleComponent(string componentName, IServiceProvider applicationServiceProvider, ILogger<ConsoleComponent> logger)
    {
        if (string.IsNullOrEmpty(componentName))
        {
            throw new ArgumentException("Plugin name cannot be null or empty.", nameof(componentName));
        }

        this.Name = componentName;
        this.ApplicationContext = applicationServiceProvider.GetRequiredService<IApplicationContext>();
        this.Logger = logger;
    }

    /// <inheritdoc/>
    public ComponentType ComponentType => ComponentType.Component;

    /// <inheritdoc/>
    public virtual IElementConfig ElementConfig { get; protected set; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

    /// <inheritdoc/>
    public string Icon { get; set; } = string.Empty;

    /// <inheritdoc/>
    public string Name { get; }

    /// <summary>
    /// Gets the application context that holds the application service provider.
    /// </summary>
    protected IApplicationContext ApplicationContext { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the component has been initialized.
    /// </summary>
    protected bool IsInitialized { get; set; } = false;

    /// <summary>
    /// Gets the logging service.
    /// </summary>
    protected ILogger Logger { get; }

    /// <summary>
    /// Gets the IServiceProvider of the module.
    /// </summary>
    protected IServiceProvider? ServiceProvider { get; private set; }

    /// <inheritdoc/>
    public virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public async Task InitAsync(CancellationToken cancellationToken = default)
    {
        if (this.IsInitialized)
        {
            this.Logger.LogError("Component has already been initialized: {name}", this.Name);
            return;
        }

        if (this.ServiceProvider is null)
        {
            throw new InvalidOperationException("Cannot init component before setting service provider. Service provider is null.");
        }

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace("Initialising Component: {name}", this.Name);
        }

        await this.OnInitAsync(cancellationToken).ConfigureAwait(false);
        this.IsInitialized = true;
    }

    /// <inheritdoc/>
    public void SetServiceProvider(IServiceProvider serviceProvider) => this.ServiceProvider = serviceProvider;

    /// <inheritdoc/>
    public async Task ShutdownAsync(CancellationToken cancellationToken = default) => await Task.CompletedTask;

    /// <summary>
    /// Asynchronously performs component-specific initialization logic.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once the component-specific initialization logic has finished.</returns>
    protected virtual async Task OnInitAsync(CancellationToken cancellationToken) => await Task.CompletedTask;
}
