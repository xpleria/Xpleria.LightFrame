// -------------------------------------------------------------------------------
// <copyright file="ServiceFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.CommandLine;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.ServiceHosting;

/// <summary>
/// A static class used to run an application as a Service without Topshelf. Everything runs off
/// the one generic-host path the service builds (console, Windows service and systemd differ only
/// by the service context the host detects, not by a framework branch), and single-instance is a
/// per-instance file lock.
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
        where TService : class, IService, new() => RunAsync<TService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess).GetAwaiter().GetResult();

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
        AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(AssemblyResolver.ComponentResolver);

        // Single-instance guard: a per-instance file lock in a machine-scoped directory (the
        // instance name comes from the P1 resolution seam). Released when the method returns.
        using var instanceLock = singleInstanceProcess ? TryAcquireInstanceLock<TService>() : null;
        if (singleInstanceProcess && instanceLock is null)
        {
            return;
        }

        serviceInfo ??= ServiceInfo.Default();

        var service = new TService();
        var started = await service.StartAsync(serviceInfo, hostingEnvironment, configureServices, onServiceProviderCreated).ConfigureAwait(false);
        if (!started)
        {
            return;
        }

        await service.WaitForInitializationAsync().ConfigureAwait(false);
        await WaitForStoppedAsync(service).ConfigureAwait(false);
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
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void RunConsoleApplication(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        Run<ApplicationService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the console application asynchronously and waits until it stops.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task that completes when the service stops.</returns>
    public static Task RunConsoleApplicationAsync(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        return RunAsync<ApplicationService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    private static InstanceLock? TryAcquireInstanceLock<TService>()
        where TService : class, IService, new()
    {
        var configuration = DefaultConfiguration.BuildConfiguration();
        var paths = new LightFramePaths(configuration);
        var applicationName = typeof(TService).Assembly.GetName().Name ?? "Xpleria.LightFrame";
        return InstanceLock.TryAcquire(applicationName, paths.Instance);
    }

    private static async Task WaitForStoppedAsync(IService service)
    {
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void Handler(object? sender, EventArgs eventArgs)
        {
            service.Stopped -= Handler;
            stopped.TrySetResult();
        }

        service.Stopped += Handler;

        await stopped.Task.ConfigureAwait(false);
    }
}
