// -------------------------------------------------------------------------------
// <copyright file="ServiceStartupCoordinator.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.ServiceHosting;

using System;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Service;

/// <summary>
/// A class that coordinates the startup of a service, ensuring single instance execution and service creation.
/// </summary>
internal sealed class ServiceStartupCoordinator
{
    private readonly ILogger logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceStartupCoordinator"/> class.
    /// </summary>
    public ServiceStartupCoordinator()
    {
        var type = typeof(ServiceStartupCoordinator);
        this.logger = LogFactory.GetLogger(type.FullName ?? type.Name);
    }

    /// <summary>
    /// Ensures that only a single instance of the process is running. If another instance is detected, it logs an error and waits for user input before exiting.
    /// </summary>
    /// <param name="singleInstanceProcess">Indicates whether only a single instance of the process should exist.</param>
    /// <returns><c>true</c> if no other instance is running or if single instance enforcement is disabled; otherwise, <c>false</c>.</returns>
    public bool EnsureSingleInstance(bool singleInstanceProcess)
    {
        if (!singleInstanceProcess)
        {
            return true;
        }

        var current = Process.GetCurrentProcess().ProcessName;
        if (Process.GetProcessesByName(current).Length > 1)
        {
            this.logger.LogError("Instance already running! Cannot start Application");
            this.logger.LogError("Press any key to exit...");
            Console.ReadKey();
            return false;
        }

        return true;
    }
}