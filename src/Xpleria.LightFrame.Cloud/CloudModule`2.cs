// -------------------------------------------------------------------------------
// <copyright file="CloudModule`2.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Cloud;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using WebApp = Microsoft.AspNetCore.Builder.WebApplication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Web;
using Xpleria.LightFrame.Cloud.Hosting;

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TComponent">The interface to be implemented by the module's components.</typeparam>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
public abstract class CloudModule<TComponent, TPlugin> : WebModule<TComponent, TPlugin>, ICloudModule
    where TComponent : class, IComponent
    where TPlugin : IPlugin
{
    private readonly TaskCompletionSource webHostStartedTcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Initializes a new instance of the <see cref="CloudModule{TComponent, TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    protected CloudModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<CloudModule<TComponent, TPlugin>> logger)
        : base(moduleName, applicationServiceProvider, logger)
    {
        this.ApplicationContext.CancellationToken.Register(() => this.webHostStartedTcs.TrySetResult());
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CloudModule{TComponent, TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    protected CloudModule(string moduleName, string moduleWebPath, IServiceProvider applicationServiceProvider, ILogger<CloudModule<TComponent, TPlugin>> logger)
        : base(moduleName, moduleWebPath, applicationServiceProvider, logger)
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
    public void ConfigureApp(WebApp applicationBuilder)
    {
        this.ConfigureAppInternal(applicationBuilder);
        this.webHostStartedTcs.TrySetResult();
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

    /// <inheritdoc/>
    protected override async Task OnStartHostAsync(CancellationToken cancellationToken = default)
    {
        this.Host = CloudHost.RunAsync(this.ApplicationContext, this.ConfigureServicesInternal, this.ConfigureApp);

        await this.webHostStartedTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}
