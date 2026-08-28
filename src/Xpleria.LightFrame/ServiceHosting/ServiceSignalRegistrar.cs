// -------------------------------------------------------------------------------
// <copyright file="ServiceSignalRegistrar.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.ServiceHosting;

using System;
using System.Runtime.Loader;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Service;

/// <summary>
/// A class that registers and unregisters signal handlers for service lifecycle events, such as console cancel key press, process exit, and assembly unloading.
/// It ensures that the service's OnStop method is called appropriately when these events occur.
/// </summary>
internal sealed class ServiceSignalRegistrar
{
#if NET9_0_OR_GREATER
    private readonly Lock stopLock = new();
#else
    private readonly object stopLock = new();
#endif

    private readonly ILogger logger;
    private Task? stopTask;
    private IService? service;
    private bool isRegistered;

    private ConsoleCancelEventHandler? cancelHandler;
    private EventHandler? processExitHandler;
    private Action<AssemblyLoadContext>? unloadingEventHandler;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceSignalRegistrar"/> class
    /// and sets up logging for the registrar.
    /// </summary>
    public ServiceSignalRegistrar()
    {
        var type = typeof(ServiceSignalRegistrar);
        this.logger = LogFactory.GetLogger(type.FullName ?? type.Name);
    }

    /// <summary>
    /// Registers the signal handlers for the specified service. Calling this method
    /// multiple times is safe; only the first registration is applied.
    /// </summary>
    /// <param name="service">
    /// The service instance for which the signal handlers are being registered.
    /// </param>
    public void Register(IService service)
    {
        ArgumentNullException.ThrowIfNull(service);

        lock (this.stopLock)
        {
            if (this.isRegistered)
            {
                return;
            }

            this.service = service;

            this.cancelHandler = (sender, e) =>
            {
                try
                {
                    e.Cancel = true;

                    this.StopOnceAsync().ConfigureAwait(false).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, "{message}", ex.Message);
                }
            };

            this.processExitHandler = (sender, e) =>
            {
                try
                {
                    this.StopOnceAsync().ConfigureAwait(false).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, "{message}", ex.Message);
                }
            };

            this.unloadingEventHandler = ctx =>
            {
                try
                {
                    _ = this.StopOnceAsync().ContinueWith(task => this.logger.LogError(task.Exception, "Service shutdown failed."), CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, "{message}", ex.Message);
                }
            };

            Console.CancelKeyPress += this.cancelHandler;
            AppDomain.CurrentDomain.ProcessExit += this.processExitHandler;

            try
            {
                AssemblyLoadContext.Default.Unloading += this.unloadingEventHandler;
            }
            catch (Exception ex)
            {
                this.logger.LogError(ex, "{message}", ex.Message);
            }

            this.isRegistered = true;
        }
    }

    /// <summary>
    /// Unregisters the signal handlers. Calling this method multiple times is safe.
    /// Any shutdown already in progress is allowed to complete, but a subsequent
    /// registration starts with a fresh shutdown task.
    /// </summary>
    public void Unregister()
    {
        lock (this.stopLock)
        {
            if (!this.isRegistered)
            {
                return;
            }

            if (this.cancelHandler is not null)
            {
                try
                {
                    Console.CancelKeyPress -= this.cancelHandler;
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, "Failed to unregister the console cancel handler.");
                }

                this.cancelHandler = null;
            }

            if (this.processExitHandler is not null)
            {
                try
                {
                    AppDomain.CurrentDomain.ProcessExit -= this.processExitHandler;
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, "Failed to unregister the process exit handler.");
                }

                this.processExitHandler = null;
            }

            if (this.unloadingEventHandler is not null)
            {
                try
                {
                    AssemblyLoadContext.Default.Unloading -= this.unloadingEventHandler;
                }
                catch (Exception ex)
                {
                    this.logger.LogError(ex, "Failed to unregister the assembly unloading handler.");
                }

                this.unloadingEventHandler = null;
            }

            this.isRegistered = false;
            this.service = null;

            // A future Register() must get a fresh shutdown task.
            this.stopTask = null;
        }
    }

    private Task StopOnceAsync()
    {
        lock (this.stopLock)
        {
            if (!this.isRegistered || this.service is null)
            {
                return Task.CompletedTask;
            }

            return this.stopTask ??= this.service.StopAsync();
        }
    }
}
