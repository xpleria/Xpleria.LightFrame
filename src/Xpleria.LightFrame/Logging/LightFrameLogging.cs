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
    /// <see cref="ILoggerFactory"/>. Add/replace providers as needed.
    /// </summary>
    /// <remarks>
    /// This is global mutable state and must be set before services are built; it cannot vary
    /// per scope. The host-level replacement is to configure logging through
    /// <c>ConfigureHost(IHostApplicationBuilder)</c> (the pre-<c>Build()</c> hook), where
    /// <c>builder.Logging</c> drives the DI-registered factory and levels come from the
    /// configuration's <c>Logging</c> section. This hook is kept working for existing consumers.
    /// </remarks>
    [Obsolete("Configure logging through the host (ConfigureHost(IHostApplicationBuilder).Logging) instead; this static hook is removed at the next major version.")]
    public static Action<ILoggingBuilder>? Configure { get; set; }
}