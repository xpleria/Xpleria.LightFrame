// -------------------------------------------------------------------------------
// <copyright file="LogHub.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.SignalR.Hubs;

using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

/// <summary>
/// The SignalR hub that is used by the frontend for logging.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="LogHub"/> class.
/// </remarks>
/// <param name="logger">The logging service.</param>
public class LogHub(ILogger<LogHub> logger) : Hub
{
    private readonly ILogger logger = logger;

    /// <summary>
    /// Writes a critical log message.
    /// </summary>
    /// <param name="message">The log message.</param>
    public void LogCritical(string message)
    {
        this.logger.LogCritical("{Message}", message);
    }

    /// <summary>
    /// Writes a debug log message.
    /// </summary>
    /// <param name="message">The log message.</param>
    public void LogDebug(string message)
    {
        this.logger.LogDebug("{Message}", message);
    }

    /// <summary>
    /// Writes an error log message.
    /// </summary>
    /// <param name="message">The log message.</param>
    public void LogError(string message)
    {
        this.logger.LogError("{Message}", message);
    }

    /// <summary>
    /// Writes an information log message.
    /// </summary>
    /// <param name="message">The log message.</param>
    public void LogInformation(string message)
    {
        this.logger.LogInformation("{Message}", message);
    }

    /// <summary>
    /// Writes a trace log message.
    /// </summary>
    /// <param name="message">The log message.</param>
    public void LogTrace(string message)
    {
        this.logger.LogTrace("{Message}", message);
    }

    /// <summary>
    /// Writes a warning log message.
    /// </summary>
    /// <param name="message">The log message.</param>
    public void LogWarning(string message)
    {
        this.logger.LogWarning("{Message}", message);
    }
}