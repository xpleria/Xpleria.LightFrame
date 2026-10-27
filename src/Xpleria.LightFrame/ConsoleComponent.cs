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
public abstract class ConsoleComponent : BaseFirstClassElement, IComponent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleComponent"/> class.
    /// </summary>
    /// <param name="componentName">The name of the component.</param>
    /// <param name="applicationServiceProvider">The service provider of the application.</param>
    /// <param name="logger">The logging service.</param>
    protected ConsoleComponent(string componentName, IServiceProvider applicationServiceProvider, ILogger<ConsoleComponent> logger)
        : base(componentName, ComponentType.Component)
    {
        if (string.IsNullOrEmpty(componentName))
        {
            throw new ArgumentException("Plugin name cannot be null or empty.", nameof(componentName));
        }

        this.ApplicationContext = applicationServiceProvider.GetRequiredService<IApplicationContext>();
        this.Logger = logger;
    }

    /// <summary>
    /// Gets the application context that holds the application service provider.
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
    public virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public void SetServiceProvider(IServiceProvider serviceProvider) => this.ServiceProvider = serviceProvider;

    /// <inheritdoc/>
    public sealed override Task InitAsync(CancellationToken cancellationToken = default) => base.InitAsync(cancellationToken);

    /// <inheritdoc/>
    public sealed override Task ShutdownAsync(CancellationToken cancellationToken = default) => base.ShutdownAsync(cancellationToken);

    /// <inheritdoc/>
    protected override void OnAlreadyInitialized() => this.Logger.LogError("Component has already been initialized: {Name}", this.Name);

    /// <summary>
    /// Performs component-specific pre-initialization checks.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once pre-initialization checks have finished.</returns>
    protected override Task OnBeforeInitAsync(CancellationToken cancellationToken = default)
    {
        if (this.ServiceProvider is null)
        {
            throw new InvalidOperationException("Cannot init component before setting service provider. Service provider is null.");
        }

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace("Initialising Component: {Name}", this.Name);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Asynchronously performs component-specific initialization logic.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once the component-specific initialization logic has finished.</returns>
    protected override Task OnInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
