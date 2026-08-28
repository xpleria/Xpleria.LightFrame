// -------------------------------------------------------------------------------
// <copyright file="LightFrameLogging.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Logging;

using Microsoft.Extensions.Logging;

/// <summary>
/// Extension point for configuring LightFrame's logging pipeline.
/// Set <see cref="Configure"/> once, before starting the application/service,
/// to plug in NLog, Serilog, log4net, or any other Microsoft.Extensions.Logging provider.
/// If left unset, LightFrame falls back to a simple console logger.
/// </summary>
public static class LightFrameLogging
{
    /// <summary>
    /// Gets or sets the delegate used to configure both the bootstrap logger
    /// (used before the DI service provider exists) and the application's DI-registered
    /// <see cref="ILoggerFactory"/>. Called with <see cref="LogLevel.Trace"/> as the
    /// default minimum level already set — add/replace providers as needed.
    /// </summary>
    public static Action<ILoggingBuilder>? Configure { get; set; }
}