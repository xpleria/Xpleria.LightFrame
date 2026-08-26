// -------------------------------------------------------------------------------
// <copyright file="CloudService.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Cloud;

using System;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.Web;

/// <summary>
/// A static class used to run ASP .Net Core Cloud Applications.
/// </summary>
public static class CloudService
{
    /// <summary>
    /// Starts the cloud service. This call is blocking.
    /// </summary>
    /// <typeparam name="TService">The type of the service.</typeparam>
    /// <typeparam name="TCloudApplication">The type of the cloud application.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void Run<TService, TCloudApplication>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TService : class, IService<TCloudApplication>, new()
        where TCloudApplication : ICloudApplication
    {
        var logger = LogFactory.GetLogger(typeof(CloudService).FullName!);

        AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(AssemblyResolver.ComponentResolver);

        var service = new TService();

        if (singleInstanceProcess && Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName).Length > 1)
        {
            logger.LogError("Instance already running! Cannot start Application");
            logger.LogError("Press any key to exit...");
            Console.ReadKey();
            return;
        }

        serviceInfo ??= ServiceInfo.Default();

        service.Start(serviceInfo, hostingEnvironment, configureServices, onServiceProviderCreated);

        service.WaitForInitialization();

        service.Application?.WaitForShutdown();
    }

    /// <summary>
    /// Starts the cloud service asynchronously.
    /// </summary>
    /// <typeparam name="TService">The type of the service.</typeparam>
    /// <typeparam name="TCloudApplication">The type of the cloud application.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task RunAsync<TService, TCloudApplication>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TService : class, IService<TCloudApplication>, new()
        where TCloudApplication : ICloudApplication
    {
        var logger = LogFactory.GetLogger(typeof(CloudService).FullName!);

        AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(AssemblyResolver.ComponentResolver);

        var service = new TService();

        if (singleInstanceProcess && Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName).Length > 1)
        {
            logger.LogError("Instance already running! Cannot start Application");
            logger.LogError("Press any key to exit...");
            Console.ReadKey();
        }

        serviceInfo ??= ServiceInfo.Default();

        await service.StartAsync(serviceInfo, hostingEnvironment, configureServices, onServiceProviderCreated).ConfigureAwait(false);

        await service.WaitForInitializationAsync().ConfigureAwait(false);

        if (service.Application is null)
        {
            return;
        }

        await service.Application.WaitForShutdownAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Starts the service.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void Run(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onContainerCreate = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        Run<GenericService<CloudApplication>, CloudApplication>(serviceInfo, configureServices, onContainerCreate, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the service.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task RunAsync(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onContainerCreate = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        await RunAsync<GenericService<CloudApplication>, CloudApplication>(serviceInfo, configureServices, onContainerCreate, hostingEnvironment, singleInstanceProcess).ConfigureAwait(false);
    }
}