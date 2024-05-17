// -------------------------------------------------------------------------------
// <copyright file="FixedConstants.cs" company="Xpleria.com">
//   Copyright (c) 2024 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.App.Config;

/// <summary>
/// The Fixed constants for the app framework.
/// </summary>
internal static class FixedConstants
{
    /// <summary>
    /// Gets the base directory of the application.
    /// </summary>
    public static string BaseDirectory { get; } = AppDomain.CurrentDomain.BaseDirectory ?? $".{Path.DirectorySeparatorChar}";

    /// <summary>
    /// Gets the name of the NLog config file "NLog.config".
    /// </summary>
    public static string NLogConfigFile { get; private set; } = "NLog.config";

    /// <summary>
    /// Gets the name of the debug NLog config file "NLog.debug.config".
    /// </summary>
    public static string NLogDebugConfigFile { get; private set; } = "NLog.debug.config";
}