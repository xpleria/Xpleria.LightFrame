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

        void Handler(object? s, EventArgs e)
        {
            service.Stopped -= Handler;
            stopped.TrySetResult();
        }

        service.Stopped += Handler;

        return stopped.Task;
    }
}