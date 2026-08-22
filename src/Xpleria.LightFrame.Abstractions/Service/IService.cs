// -------------------------------------------------------------------------------
// <copyright file="IService.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Service;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Enums;

/// <summary>
/// An interface for a service.
/// </summary>
public interface IService
{
    /// <summary>
    /// An event fired when the service is started.
    /// </summary>
    public event EventHandler<EventArgs> Started;

    /// <summary>
    /// An event fired when the service is stopped.
    /// </summary>
    public event EventHandler<EventArgs> Stopped;

    /// <summary>
    /// Gets the service information.
    /// </summary>
    IServiceInfo? ServiceInfo { get; }

    /// <summary>
    /// A callback method that is called when the service is being started.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="hostingEnvironmentType">The type of the hosting environment.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application container is created.</param>
    /// <returns>Whether the service was started successfully.</returns>
    bool Start(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null);

    /// <summary>
    /// Asynchronously starts the service, awaiting until application initialization has completed.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="hostingEnvironmentType">The type of the hosting environment.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application container is created.</param>
    /// <param name="cancellationToken">A token used to cancel the wait for start-up.</param>
    /// <returns>Whether the service was started successfully.</returns>
    /// <remarks>
    /// The default implementation invokes <see cref="Start"/> on a background thread and does not itself
    /// wait for the application inside the service to finish initializing. Implementations should override
    /// this member to also await <see cref="WaitForInitializationAsync"/>-equivalent completion, the way
    /// <c>GenericService&lt;TApplication&gt;</c> does, so callers get a single awaitable "fully started" call.
    /// </remarks>
    Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => this.Start(serviceInfo, hostingEnvironmentType, configureServices, onServiceProviderCreated), cancellationToken);
    }

    /// <summary>
    /// A callback method that is called when the service is stopping.
    /// </summary>
    /// <returns>Whether the service was stopped successfully.</returns>
    bool Stop();

    /// <summary>
    /// Asynchronously stops the service.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Whether the service was stopped successfully.</returns>
    /// <remarks>
    /// The default implementation invokes <see cref="Stop"/> on a background thread.
    /// </remarks>
    Task<bool> StopAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.Stop, cancellationToken);
    }

    /// <summary>
    /// Blocks the calling thread until initialization is complete.
    /// </summary>
    void WaitForInitialization();

    /// <summary>
    /// Asynchronously waits until initialization is complete.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel waiting. It does not cancel initialization itself.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    /// <remarks>
    /// The default implementation wraps <see cref="WaitForInitialization"/> on a background thread.
    /// </remarks>
    Task WaitForInitializationAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.WaitForInitialization, cancellationToken);
    }

    /// <summary>
    /// A callback method that is called when the service is being started.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="hostingEnvironmentType">The type of the hosting environment.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application container is created.</param>
    /// <returns>Whether the service was started successfully.</returns>
    [Obsolete("Renamed to Start, to be consistent with the bare-verb lifecycle naming used by IApplication, IModule and IPlugin (Init/Enable/Disable). This member forwards to Start and will be removed in a future major version.")]
    bool OnStart(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null)
        => this.Start(serviceInfo, hostingEnvironmentType, configureServices, onServiceProviderCreated);

    /// <summary>
    /// A callback method that is called when the service is stopping.
    /// </summary>
    /// <returns>Whether the service was stopped successfully.</returns>
    [Obsolete("Renamed to Stop, to be consistent with the bare-verb lifecycle naming used by IApplication, IModule and IPlugin (Init/Enable/Disable). This member forwards to Stop and will be removed in a future major version.")]
    bool OnStop() => this.Stop();
}
