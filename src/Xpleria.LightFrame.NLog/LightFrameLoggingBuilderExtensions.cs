// -------------------------------------------------------------------------------
// <copyright file="LightFrameLoggingBuilderExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.NLog;

using Microsoft.Extensions.Logging;
using global::NLog.Extensions.Logging;

/// <summary>
/// Extension methods for configuring LightFrame logging with NLog.
/// </summary>
public static class LightFrameLoggingBuilderExtensions
{
    /// <summary>
    /// Adds NLog to LightFrame, writing a default embedded NLog.config to the
    /// application base directory if one doesn't already exist there.
    /// </summary>
    /// <param name="builder">The logging builder.</param>
    /// <param name="debug">Whether to enable debug mode.</param>
    /// <returns>The logging builder object.</returns>
    public static ILoggingBuilder AddLightFrameNLog(this ILoggingBuilder builder, bool debug = false)
    {
        return builder.AddNLog(Path.Combine(AppContext.BaseDirectory, debug ? LoggingConstants.NLogDebugConfigFile : LoggingConstants.NLogConfigFile));
    }
}