// -------------------------------------------------------------------------------
// <copyright file="FixedConstants.cs" company="Xpleria.com">
//   Copyright (c) 2024 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.App.Config;
internal static class FixedConstants
{
    /// <summary>
    /// The base directory of the application.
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
