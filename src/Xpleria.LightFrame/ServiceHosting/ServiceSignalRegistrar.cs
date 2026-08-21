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
    private readonly ILogger logger;

    private ConsoleCancelEventHandler? cancelHandler;
    private EventHandler? processExitHandler;
    private Action? unloadingHandler;
    private Action<AssemblyLoadContext>? unloadingEventHandler;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceSignalRegistrar"/> class and sets up logging for the registrar.
    /// </summary>
    public ServiceSignalRegistrar()
    {
        var type = typeof(ServiceSignalRegistrar);
        this.logger = LogFactory.GetLogger(type.FullName ?? type.Name);
    }

    /// <summary>
    /// Registers the signal handlers for the specified service. This method sets up handlers for console cancel key press, process exit,
    /// and assembly unloading events, ensuring that the service's OnStop method is called when these events occur.
    /// </summary>
    /// <param name="service">The service instance for which the signal handlers are being registered. The service must implement the <see cref="IService"/> interface.</param>
    public void Register(IService service)
    {
        this.cancelHandler = (sender, e) =>
        {
            try
            {
                e.Cancel = true;
                service.OnStop();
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
                service.OnStop();
            }
            catch (Exception ex)
            {
                this.logger.LogError(ex, "{message}", ex.Message);
            }
        };

        this.unloadingHandler = () =>
        {
            try
            {
                service.OnStop();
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
            this.unloadingEventHandler = ctx => this.unloadingHandler?.Invoke();
            AssemblyLoadContext.Default.Unloading += this.unloadingEventHandler;
        }
        catch
        {
            // platform does not support unloading
        }
    }

    /// <summary>
    /// Unregisters the signal handlers that were previously registered for the service. This method removes the handlers for console cancel key press, process exit,
    /// and assembly unloading events.
    /// </summary>
    public void Unregister()
    {
        try
        {
            if (this.cancelHandler != null)
            {
                Console.CancelKeyPress -= this.cancelHandler;
            }

            if (this.processExitHandler != null)
            {
                AppDomain.CurrentDomain.ProcessExit -= this.processExitHandler;
            }

            try
            {
                if (this.unloadingEventHandler != null)
                {
                    AssemblyLoadContext.Default.Unloading -= this.unloadingEventHandler;
                }
            }
            catch
            {
                // ignore
            }
        }
        catch (Exception ex)
        {
            this.logger.LogError(ex, "{message}", ex.Message);
        }
    }
}