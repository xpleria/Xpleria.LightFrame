// -------------------------------------------------------------------------------
// <copyright file="IService.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Service;

using System;
using Lamar;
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
    /// A callback method that is called when the service is being started.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="hostingEnvironmentType">The type of the hosting environment.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <returns>Whether the service was started successfully.</returns>
    bool OnStart(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<ServiceRegistry>? configureServices = null, Action<IContainer>? onContainerCreate = null);

    /// <summary>
    /// A callback method that is called when the service is stopping.
    /// </summary>
    /// <returns>|Wheher the service was stopped successfully.</returns>
    bool OnStop();

    /// <summary>
    /// Blocks the calling thread until initialization is complete.
    /// </summary>
    void WaitForInitialization();
}