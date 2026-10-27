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
public abstract class BaseModule : BaseFirstClassElement, IModule
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseModule"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    protected BaseModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<BaseModule> logger)
        : base(moduleName, ComponentType.Module)
    {
        if (string.IsNullOrEmpty(moduleName))
        {
            throw new ArgumentException("Module name cannot be null or empty.", nameof(moduleName));
        }

        this.Logger = logger;
        this.ApplicationContext = applicationServiceProvider.GetRequiredService<IApplicationContext>();
    }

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

    /// <inheritdoc/>
    protected override void OnAlreadyInitialized()
    {
        this.Logger.LogError("Module has already been initialized: {Name}", this.Name);
    }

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
            this.Logger.LogTrace(" -- Configuring services for Module: {Module}", this.Name);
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
}
