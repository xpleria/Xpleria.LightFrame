// -------------------------------------------------------------------------------
// <copyright file="ServiceFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.App.AspNetCore;

using Lamar;
using Xpleria.App.Enums;
using Xpleria.App.Service;

/// <summary>
/// A static class used to run the ASP .Net Core application as a Service using Topshelf.
/// </summary>
public static class ServiceFactory
{
    /// <summary>
    /// Starts the service.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void RunSelfHostApplication(IServiceInfo? serviceInfo = null, Action<ServiceRegistry>? configureServices = null, Action<IContainer>? onContainerCreate = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        App.ServiceFactory.Run<SelfHostService>(serviceInfo, configureServices, onContainerCreate, hostingEnvironment, singleInstanceProcess);
    }
}