// -------------------------------------------------------------------------------
// <copyright file="LoggingConstants.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.NLog;

/// <summary>
/// The Logging constants for the app framework.
/// </summary>
internal static class LoggingConstants
{
    /// <summary>
    /// Gets the name of the NLog config file "NLog.config".
    /// </summary>
    public static string NLogConfigFile { get; private set; } = "NLog.config";

    /// <summary>
    /// Gets the name of the debug NLog config file "NLog.debug.config".
    /// </summary>
    public static string NLogDebugConfigFile { get; private set; } = "NLog.debug.config";
}