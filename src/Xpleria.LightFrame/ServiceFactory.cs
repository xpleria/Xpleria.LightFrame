// -------------------------------------------------------------------------------
// <copyright file="ServiceFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;
using Xpleria.LightFrame.CommandLine;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.ServiceHosting;

/// <summary>
/// A static class used to run an application as a Service without Topshelf.
/// </summary>
public static class ServiceFactory
{
    /// <summary>
    /// Starts the service. This call is blocking.
    /// </summary>
    /// <typeparam name="TService">The type of the service.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void Run<TService>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TService : class, IService, new()
    {
        // Ensure framework constants are initialized early and deterministically
        Constants.Initialize(ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs()));
        AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(AssemblyResolver.ComponentResolver);

        var startup = new ServiceStartupCoordinator();
        if (!startup.EnsureSingleInstance(singleInstanceProcess))
        {
            return;
        }

        serviceInfo ??= ServiceInfo.Default();

        var service = new TService();
        var signals = new ServiceSignalRegistrar();
        var lifecycle = new ServiceLifecycleRunner();

        signals.Register(service);

        void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IOptionsProvider, BaseApplicationOptions>();
            configureServices?.Invoke(services);
        }

        var started = lifecycle.StartService(service, serviceInfo, hostingEnvironment, ConfigureServices, onServiceProviderCreated);

        if (!started)
        {
            signals.Unregister();
            return;
        }

        lifecycle.WaitForInitialization(service);
        lifecycle.WaitForStop(service);

        signals.Unregister();
    }

    /// <summary>
    /// Starts the service asynchronously and waits until it stops.
    /// </summary>
    /// <typeparam name="TService">The type of the service.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task that completes when the service stops.</returns>
    public static async Task RunAsync<TService>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TService : class, IService, new()
    {
        Constants.Initialize(ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs()));
        AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(AssemblyResolver.ComponentResolver);

        var startup = new ServiceStartupCoordinator();
        if (!startup.EnsureSingleInstance(singleInstanceProcess))
        {
            return;
        }

        serviceInfo ??= ServiceInfo.Default();

        var service = new TService();
        var signals = new ServiceSignalRegistrar();
        var lifecycle = new ServiceLifecycleRunner();

        signals.Register(service);

        void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IOptionsProvider, BaseApplicationOptions>();
            configureServices?.Invoke(services);
        }

        try
        {
            var started = await service.StartAsync(serviceInfo, hostingEnvironment, ConfigureServices, onServiceProviderCreated).ConfigureAwait(false);
            if (!started)
            {
                return;
            }

            await service.WaitForInitializationAsync().ConfigureAwait(false);
            await lifecycle.WaitForStopAsync(service).ConfigureAwait(false);
        }
        finally
        {
            signals.Unregister();
        }
    }

    /// <summary>
    /// Starts the service. This call is blocking.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    /// <typeparam name="TApplicationDevConfig">The type of the service.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void Run<TApplication, TApplicationDevConfig>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TApplication : BaseApplication, new()
    {
        Run<GenericService<TApplication>>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the service asynchronously and waits until it stops.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    /// <typeparam name="TApplicationDevConfig">The type of the service.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task that completes when the service stops.</returns>
    public static Task RunAsync<TApplication, TApplicationDevConfig>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TApplication : BaseApplication, new()
    {
        return RunAsync<GenericService<TApplication>>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the service.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void RunConsoleApplication(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onContainerCreate = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        Run<ApplicationService>(serviceInfo, configureServices, onContainerCreate, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the console application asynchronously and waits until it stops.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task that completes when the service stops.</returns>
    public static Task RunConsoleApplicationAsync(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onContainerCreate = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        return RunAsync<ApplicationService>(serviceInfo, configureServices, onContainerCreate, hostingEnvironment, singleInstanceProcess);
    }
}