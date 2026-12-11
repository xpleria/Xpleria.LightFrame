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
    /// An event fired after the service and its hosted resources have completed shutdown.
    /// </summary>
    public event EventHandler<EventArgs> Stopped;

    /// <summary>
    /// Gets the service information.
    /// </summary>
    IServiceInfo? ServiceInfo { get; }

    /// <summary>
    /// Asynchronously starts the service, awaiting until application initialization has completed.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="hostingEnvironmentType">The type of the hosting environment.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="cancellationToken">A token used to cancel the wait for start-up.</param>
    /// <returns>Whether the service was started successfully.</returns>
    Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously stops the service.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Whether the service was stopped successfully.</returns>
    Task<bool> StopAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously waits until initialization is complete.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel waiting. It does not cancel initialization itself.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    Task WaitForInitializationAsync(CancellationToken cancellationToken = default);
}
