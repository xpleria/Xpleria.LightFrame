// -------------------------------------------------------------------------------
// <copyright file="Constants.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Mono.Options;
using Xpleria.LightFrame.Config;

/// <summary>
/// A static class containg the constants for the application framework.
/// </summary>
public static class Constants
{
    /// <summary>
    /// Gets the command line args for application instance.
    /// </summary>
    public static OptionSet InstanceArgs { get; } = ConstantsInternal.InstanceArgs;

    /// <summary>
    /// Gets the name of the config folder "dev-config.json".
    /// </summary>
    public static string ApplicationDevConfigFileName => ConstantsInternal.ApplicationDevConfigFileName;

    /// <summary>
    /// Gets the name of the config folder "user-settings.json".
    /// </summary>
    public static string ApplicationUserSettingsFileName => ConstantsInternal.ApplicationUserSettingsFileName;

    /// <summary>
    /// Gets the base directory of the application.
    /// </summary>
    public static string BaseDirectory => FixedConstants.BaseDirectory;

    /// <summary>
    /// Gets the name of the config folder "Config".
    /// </summary>
    public static string ConfigFolderPath => ConstantsInternal.ConfigFolderPath;

    /// <summary>
    /// Gets the name of the dependencies folder "Dependencies".
    /// </summary>
    public static string DependenciesFolderName => ConstantsInternal.DependenciesFolderName;

    /// <summary>
    /// Gets the path to the modules folder "Modules".
    /// </summary>
    public static string ModulesFolderPath => ConstantsInternal.ModulesFolderPath;

    /// <summary>
    /// Gets the name of the NLog config file "NLog.config".
    /// </summary>
    public static string NLogConfigFile => ConstantsInternal.NLogConfigFile;

    /// <summary>
    /// Gets the name of the debug NLog config file "NLog.debug.config".
    /// </summary>
    public static string NLogDebugConfigFile => ConstantsInternal.NLogDebugConfigFile;

    /// <summary>
    /// Gets the path to the the plugins folder "Modules/Plugins".
    /// </summary>
    public static string PluginsFolderPath => ConstantsInternal.PluginsFolderPath;
}