// -------------------------------------------------------------------------------
// <copyright file="CloudModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Cloud;

using System.Threading;
using Lamar;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Web;
using Xpleria.LightFrame.Cloud.Hosting;

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
public abstract class CloudModule<TPlugin> : WebModule<TPlugin>, ICloudModule
    where TPlugin : IPlugin
{
    private readonly ManualResetEvent webHostStartedEvent = new(false);

    /// <summary>
    /// Initializes a new instance of the <see cref="CloudModule{TPluginType}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationContainer">The application's IoC Container.</param>
    public CloudModule(string moduleName, IContainer applicationContainer, ILogger<CloudModule<TPlugin>> logger)
        : base(moduleName, applicationContainer, logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CloudModule{TPluginType}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationContainer">The application's IoC Container.</param>
    public CloudModule(string moduleName, string moduleWebPath, IContainer applicationContainer, ILogger<CloudModule<TPlugin>> logger)
        : base(moduleName, moduleWebPath, applicationContainer, logger)
    {
        this.ApplicationContext.CancellationToken.Register(() => this.webHostStartedEvent.Set());
    }

    /// <summary>
    /// Gets the ASP .Net Core host object.
    /// </summary>
    protected IHost? Host { get; private set; }

    /// <summary>
    /// Configures the application.
    /// </summary>
    /// <param name="applicationBuilder">The application builder.</param>
    public void ConfigureApp(IApplicationBuilder applicationBuilder)
    {
        this.ConfigureAppInternal(applicationBuilder);
        this.webHostStartedEvent.Set();
    }

    /// <summary>
    /// Configures the services.
    /// </summary>
    /// <param name="services">The service registry.</param>
    public void ConfigureServices(ServiceRegistry services)
    {
        this.ConfigureServicesInternal(services);
    }

    /// <inheritdoc/>
    public sealed override void Init()
    {
        base.Init();

        this.LoadAllPlugins();

        this.Host = CloudHost.RunAsync(this.ApplicationContext, this.ConfigureServices, this.ConfigureApp);

        this.webHostStartedEvent.WaitOne();

        this.SetPluginContainers();

        this.OnInit();

        this.InitPlugins();
    }

    /// <inheritdoc/>
    public void WaitForShutdown()
    {
        if (this.Host is null)
        {
            this.Logger.LogError("Cannot wait for shutdown before initialization. Initialize module first.");
            return;
        }

        this.webHostStartedEvent.WaitOne();
        this.Host.WaitForShutdown();
    }
}