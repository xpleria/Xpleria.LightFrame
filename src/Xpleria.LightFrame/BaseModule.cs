// -------------------------------------------------------------------------------
// <copyright file="BaseModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mono.Options;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Enums;

/// <summary>
/// The non-generic base class for application modules.
/// </summary>
public abstract class BaseModule : IModule
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseModule"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    public BaseModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<BaseModule> logger)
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
    public virtual IElementConfig ElementConfig { get; protected set; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

    /// <inheritdoc/>
    public string Name { get; }

    /// <inheritdoc/>
    public ComponentType ComponentType => ComponentType.Module;

    /// <inheritdoc/>
    public virtual string Icon { get; protected set; } = string.Empty;

    /// <inheritdoc/>
    public virtual OptionSet CommandLineOptions { get; protected set; } = [];

    /// <summary>
    /// Gets the application context that holds the application IServiceProvider.
    /// </summary>
    protected IApplicationContext ApplicationContext { get; }

    /// <summary>
    /// Gets or sets the module IServiceProvider.
    /// </summary>
    protected IServiceProvider? ServiceProvider { get; set; }

    /// <summary>
    /// Gets the logging service.
    /// </summary>
    protected ILogger Logger { get; }

    /// <summary>
    /// Gets a value indicating whether the module has been initialized.
    /// </summary>
    protected bool IsInitialized { get; private set; }

    /// <summary>
    /// Asynchronously initializes the module.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once the module has finished initializing.</returns>
    /// <remarks>
    /// Module base classes that spin up a real host (web, cloud, self-host)
    /// should override this member to await start-up instead of blocking on a
    /// <c>ManualResetEvent</c>, which is where the real payoff of going async lives.
    /// </remarks>
    public virtual Task InitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc/>
    public virtual Task ShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Adds logging dependency.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected virtual void AddLogging(IServiceCollection services) => DefaultConfiguration.AddLogging(services);

    /// <summary>
    /// Configures AutoMapper, Logging and configure Plugin services using
    /// <see cref="IPlugin.ConfigureServices(IServiceCollection)"/>.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected virtual void ConfigureBaseServices(IServiceCollection services)
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Configuring services for Module: {module}", this.Name);
        }

        services.AddSingleton(this.ApplicationContext);

        this.AddLogging(services);
    }

    /// <summary>
    /// Configures services for the module. Override this
    /// method to add services to the IServiceCollection.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <summary>
    /// Marks the module as initialized after the init pipeline succeeds.
    /// </summary>
    protected void CompleteInitialization() => this.IsInitialized = true;

    /// <summary>
    /// Override this method for post-initialization work.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once post-initialization work has finished.</returns>
    protected virtual Task OnInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
