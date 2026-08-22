// -------------------------------------------------------------------------------
// <copyright file="CloudModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Cloud;

using System.Threading;
using System.Threading.Tasks;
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
    private readonly TaskCompletionSource webHostStartedTcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Initializes a new instance of the <see cref="CloudModule{TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    public CloudModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<CloudModule<TPlugin>> logger)
        : base(moduleName, applicationServiceProvider, logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CloudModule{TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationContainer">The application's IoC Container.</param>
    public CloudModule(string moduleName, string moduleWebPath, IServiceProvider applicationContainer, ILogger<CloudModule<TPlugin>> logger)
        : base(moduleName, moduleWebPath, applicationContainer, logger)
    {
        this.ApplicationContext.CancellationToken.Register(() => this.webHostStartedTcs.TrySetResult());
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
        this.webHostStartedTcs.TrySetResult();
    }

    /// <inheritdoc/>
    public sealed override void Init()
    {
        base.Init();

        this.LoadAllPlugins();

        // TODO: Verify if you still need a public ConfigureServices method.
        this.Host = CloudHost.RunAsync(this.ApplicationContext, this.ConfigureServicesInternal, this.ConfigureApp);

        // Synchronous wait for async signal
        this.webHostStartedTcs.Task.GetAwaiter().GetResult();

        this.SetPluginContainers();

        this.OnInit();

        this.InitPlugins();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <see cref="CloudHost.RunAsync(IApplicationContext, System.Action{Microsoft.Extensions.DependencyInjection.IServiceCollection}, System.Action{IApplicationBuilder})"/>
    /// itself is fire-and-forget (it calls <c>host.RunAsync()</c> without awaiting it), so the genuine
    /// asynchronous improvement here is moving the wait for <see cref="ConfigureApp"/> to fire off the
    /// calling thread instead of blocking it. A fully awaited host start-up (awaiting
    /// <c>IHost.StartAsync</c> directly instead of polling a ManualResetEvent) would
    /// require changing <see cref="CloudHost"/> itself, which is out of scope here.
    /// </remarks>
    public sealed override async Task InitAsync(CancellationToken cancellationToken = default)
    {
        await base.InitAsync(cancellationToken).ConfigureAwait(false);

        this.LoadAllPlugins();

        // TODO: Verify if you still need a public ConfigureServices method.
        this.Host = CloudHost.RunAsync(this.ApplicationContext, this.ConfigureServicesInternal, this.ConfigureApp);

        await this.webHostStartedTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        this.SetPluginContainers();

        await this.OnInitAsync(cancellationToken).ConfigureAwait(false);

        await this.InitPluginsAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public void WaitForShutdown()
    {
        if (this.Host is null)
        {
            this.Logger.LogError("Cannot wait for shutdown before initialization. Initialize module first.");
            return;
        }

        this.webHostStartedTcs.Task.GetAwaiter().GetResult();
        this.Host.WaitForShutdown();
    }

    /// <summary>
    /// Asynchronously waits for the host to shut down.
    /// </summary>
    /// <param name="cancellationToken">A token used to trigger shutdown.</param>
    /// <returns>A task that completes once the host has shut down.</returns>
    public async Task WaitForShutdownAsync(CancellationToken cancellationToken = default)
    {
        if (this.Host is null)
        {
            this.Logger.LogError("Cannot wait for shutdown before initialization. Initialize module first.");
            return;
        }

        await this.webHostStartedTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        await this.Host.WaitForShutdownAsync(cancellationToken).ConfigureAwait(false);
    }
}
