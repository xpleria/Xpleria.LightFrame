// -------------------------------------------------------------------------------
// <copyright file="CloudService.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Cloud;

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.ServiceHosting;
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
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void Run<TService, TCloudApplication>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TService : class, IService<TCloudApplication>, new()
        where TCloudApplication : ICloudApplication => RunAsync<TService, TCloudApplication>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess).GetAwaiter().GetResult();

    /// <summary>
    /// Starts the cloud service asynchronously.
    /// </summary>
    /// <typeparam name="TService">The type of the service.</typeparam>
    /// <typeparam name="TCloudApplication">The type of the cloud application.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task RunAsync<TService, TCloudApplication>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TService : class, IService<TCloudApplication>, new()
        where TCloudApplication : ICloudApplication
    {
        var logger = LogFactory.GetLogger(typeof(CloudService).FullName!);

        AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(AssemblyResolver.ComponentResolver);

        // Single-instance guard: a per-instance file lock in a machine-scoped directory (the
        // instance name comes from the P1 resolution seam), not process-name counting.
        var configuration = DefaultConfiguration.BuildConfiguration();
        var paths = new LightFramePaths(configuration);
        var applicationName = typeof(TService).Assembly.GetName().Name ?? "Xpleria.LightFrame.Cloud";
        using (InstanceLock? instanceLock = singleInstanceProcess ? InstanceLock.TryAcquire(applicationName, paths.Instance) : null)
        {
            if (singleInstanceProcess && instanceLock is null)
            {
                return;
            }

            serviceInfo ??= ServiceInfo.Default();

            var service = new TService();

            await service.StartAsync(serviceInfo, hostingEnvironment, configureServices, onServiceProviderCreated).ConfigureAwait(false);

            await service.WaitForInitializationAsync().ConfigureAwait(false);

            if (service.Application is null)
            {
                return;
            }

            await service.Application.WaitForShutdownAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Starts the service.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void Run(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        Run<GenericService<CloudApplication>, CloudApplication>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the service.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public static async Task RunAsync(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        await RunAsync<GenericService<CloudApplication>, CloudApplication>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess).ConfigureAwait(false);
    }
}