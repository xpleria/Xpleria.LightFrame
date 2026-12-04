// -------------------------------------------------------------------------------
// <copyright file="ServiceFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.CommandLine;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Enums;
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
    /// Starts the application. This call is blocking.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void RunApplication<TApplication>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TApplication : BaseApplication, new()
    {
        Run<GenericService<TApplication>>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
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
        var instanceLock = singleInstanceProcess ? TryAcquireInstanceLock<TService>() : null;
        if (singleInstanceProcess && instanceLock is null)
        {
            return;
        }

        IService? service = null;
        CancellationTokenSource? runCancellation = null;
        EventHandler<EventArgs>? stopHandler = null;
        TaskCompletionSource? stopped = null;
        Task? operationInFlight = null;
        try
        {
            serviceInfo ??= ServiceInfo.Default();
            var serviceInstance = new TService();
            service = serviceInstance;
            var cancellation = new CancellationTokenSource();
            runCancellation = cancellation;
            var stopCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            stopped = stopCompletion;
            EventHandler<EventArgs> handler = (_, _) => HandleStopped(cancellation, stopCompletion);
            stopHandler = handler;
            serviceInstance.Stopped += handler;

            var startTask = serviceInstance.StartAsync(serviceInfo, hostingEnvironment, configureServices, onServiceProviderCreated, cancellation.Token);
            operationInFlight = startTask;
            if (!await WaitForOperationOrStoppedAsync(startTask, stopCompletion.Task, cancellation.Token).ConfigureAwait(false))
            {
                return;
            }

            var started = await startTask.ConfigureAwait(false);
            operationInFlight = null;
            if (!started)
            {
                return;
            }

            var initializationTask = serviceInstance.WaitForInitializationAsync(cancellation.Token);
            operationInFlight = initializationTask;
            if (!await WaitForOperationOrStoppedAsync(initializationTask, stopCompletion.Task, cancellation.Token).ConfigureAwait(false))
            {
                return;
            }

            operationInFlight = null;
            await stopCompletion.Task.ConfigureAwait(false);
        }
        finally
        {
            FinalizeRun(service, stopHandler, runCancellation, stopped, operationInFlight, instanceLock);
        }
    }

    /// <summary>
    /// Starts the application asynchronously and waits until it stops.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task that completes when the service stops.</returns>
    public static Task RunApplicationAsync<TApplication>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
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

    private static void HandleStopped(CancellationTokenSource runCancellation, TaskCompletionSource stopped)
    {
        try
        {
            runCancellation.Cancel();
            stopped.TrySetResult();
        }
        catch (ObjectDisposedException)
        {
            stopped.TrySetResult();
        }
        catch (Exception exception)
        {
            stopped.TrySetException(exception);
        }
    }

    private static async Task<bool> WaitForOperationOrStoppedAsync(Task operation, Task stopped, CancellationToken stopToken)
    {
        if (await Task.WhenAny(operation, stopped).ConfigureAwait(false) == stopped)
        {
            await stopped.ConfigureAwait(false);
            ObserveTaskFault(operation);
            return false;
        }

        try
        {
            await operation.ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (stopToken.IsCancellationRequested)
        {
            await stopped.ConfigureAwait(false);
            ObserveTaskFault(operation);
            return false;
        }
    }

    private static void FinalizeRun(IService? service, EventHandler<EventArgs>? stopHandler, CancellationTokenSource? runCancellation, TaskCompletionSource? stopped, Task? operationInFlight, InstanceLock? instanceLock)
    {
        if (service is not null && stopHandler is not null)
        {
            service.Stopped -= stopHandler;
        }

        if (stopped is not null && stopped.Task.IsFaulted)
        {
            _ = stopped.Task.Exception;
        }

        // If stop beats non-cooperative work, preserve service and lock ownership until it settles.
        if (service is not null && runCancellation is not null && stopped?.Task.IsCompleted == true && operationInFlight is { IsCompleted: false } pendingOperation)
        {
            DeferCleanupAfterOperation(pendingOperation, service, runCancellation, instanceLock);
        }
        else
        {
            DisposeOwnedResources(service, runCancellation, instanceLock);
        }
    }

    private static void DeferCleanupAfterOperation(Task operation, IService service, CancellationTokenSource runCancellation, InstanceLock? instanceLock)
    {
        var cleanupTask = CleanupAfterOperationAsync(operation, service, runCancellation, instanceLock);
        ObserveTaskFault(cleanupTask);
    }

    private static async Task CleanupAfterOperationAsync(Task operation, IService service, CancellationTokenSource runCancellation, InstanceLock? instanceLock)
    {
        try
        {
            await operation.ConfigureAwait(false);
        }
        finally
        {
            DisposeOwnedResources(service, runCancellation, instanceLock);
        }
    }

    private static void DisposeOwnedResources(IService? service, CancellationTokenSource? runCancellation, InstanceLock? instanceLock)
    {
        try
        {
            if (service is IDisposable disposableService)
            {
                disposableService.Dispose();
            }
        }
        finally
        {
            try
            {
                runCancellation?.Dispose();
            }
            finally
            {
                instanceLock?.Dispose();
            }
        }
    }

    private static void ObserveTaskFault(Task task)
    {
        _ = task.ContinueWith(
            static completedTask => _ = completedTask.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private static InstanceLock? TryAcquireInstanceLock<TService>()
        where TService : class, IService, new()
    {
        var configuration = DefaultConfiguration.BuildConfiguration();
        var paths = new LightFramePaths(configuration);
        // The entry assembly names the application. typeof(TService).Assembly is the framework
        // itself for GenericService<T> and ApplicationService, which made every LightFrame app on
        // a machine share one lock per instance name.
        var applicationName = Assembly.GetEntryAssembly()?.GetName().Name
            ?? typeof(TService).Assembly.GetName().Name
            ?? "Xpleria.LightFrame";
        return InstanceLock.TryAcquire(applicationName, paths.Instance);
    }
}
