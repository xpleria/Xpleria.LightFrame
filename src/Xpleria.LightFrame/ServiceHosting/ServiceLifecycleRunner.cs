// -------------------------------------------------------------------------------
// <copyright file="ServiceLifecycleRunner.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.ServiceHosting;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Service;

/// <summary>
/// A class that manages the lifecycle of a service, including starting, waiting for initialization, and stopping the service.
/// </summary>
internal sealed class ServiceLifecycleRunner
{
    private readonly ILogger logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceLifecycleRunner"/> class.
    /// </summary>
    public ServiceLifecycleRunner()
    {
        var type = typeof(ServiceLifecycleRunner);
        this.logger = LogFactory.GetLogger(type.FullName ?? type.Name);
    }

    /// <summary>
    /// Starts the specified service with the provided service information, hosting environment, and optional configuration actions. Returns a boolean indicating whether the service started successfully.
    /// </summary>
    /// <param name="service">The service instance to be started. Must implement the <see cref="IService"/> interface.</param>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="hostingEnvironment">The hosting environment.</param>
    /// <param name="configureServices">The configuration actions for the service collection.</param>
    /// <param name="onServiceProviderCreated">The action to be executed when the service provider is created.</param>
    /// <returns>A boolean indicating whether the service started successfully.</returns>
    public bool StartService(IService service, IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironment, Action<IServiceCollection>? configureServices, Action<IServiceProvider>? onServiceProviderCreated)
    {
        if (this.logger.IsEnabled(LogLevel.Trace))
        {
            this.logger.LogTrace("Starting service {serviceName} in {hostingEnvironment} environment...", serviceInfo.Name, hostingEnvironment);
        }

        return service.Start(serviceInfo, hostingEnvironment, configureServices, onServiceProviderCreated);
    }

    /// <summary>
    /// Waits for the specified service to complete its initialization process. If an exception occurs during the wait, it logs the error message.
    /// </summary>
    /// <param name="service">The service instance to wait for.</param>
    public void WaitForInitialization(IService service)
    {
        try
        {
            service.WaitForInitialization();
        }
        catch (Exception ex)
        {
            if (this.logger.IsEnabled(LogLevel.Error))
            {
                this.logger.LogError(ex, "{message}", ex.Message);
            }
        }
    }

    /// <summary>
    /// Waits for the specified service to stop. It subscribes to the service's Stopped event and blocks until the event is triggered. If an exception occurs during the stop process, it logs the error message.
    /// </summary>
    /// <param name="service">The service instance to wait for.</param>
    public void WaitForStop(IService service) => this.WaitForStopTask(service).GetAwaiter().GetResult();

    /// <summary>
    /// Asynchronously waits for the specified service to stop.
    /// </summary>
    /// <param name="service">The service instance to wait for.</param>
    /// <returns>A task that completes when the service has stopped.</returns>
    public Task WaitForStopAsync(IService service) => this.WaitForStopTask(service);

    private Task WaitForStopTask(IService service)
    {
        if (this.logger.IsEnabled(LogLevel.Trace))
        {
            this.logger.LogTrace("Waiting for service {serviceName} to stop...", service.ServiceInfo?.Name);
        }

        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        EventHandler<EventArgs>? handler = null;
        handler = (s, e) =>
        {
            service.Stopped -= handler;
            stopped.TrySetResult();
        };

        service.Stopped += handler;

        return stopped.Task;
    }
}