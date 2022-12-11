// -------------------------------------------------------------------------------
// <copyright file="Constants.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    /// <summary>
    /// A static class containg the constants for the application framework.
    /// </summary>
    public static class Constants
    {
        /// <summary>
        /// The name of the config folder "dev-config.json".
        /// </summary>
        public static string ApplicationDevConfigFileName { get; } = "dev-config.json";

        /// <summary>
        /// The name of the config folder "user-settings.json".
        /// </summary>
        public static string ApplicationUserSettingsFileName { get; } = "user-settings.json";

        /// <summary>
        /// The base directory of the application.
        /// </summary>
        public static string BaseDirectory { get; } = AppDomain.CurrentDomain.BaseDirectory ?? $".{Path.PathSeparator}";

        /// <summary>
        /// The name of the config folder "Config".
        /// </summary>
        public static string ConfigFolderPath { get; } = Path.Combine(BaseDirectory, "Config");

        /// <summary>
        /// The name of the dependencies folder "Dependencies".
        /// </summary>
        public static string DependenciesFolderName { get; } = "Dependencies";

        /// <summary>
        /// The path to the modules folder "Modules".
        /// </summary>
        public static string ModulesFolderPath { get; } = Path.Combine(BaseDirectory, "Modules");

        /// <summary>
        /// The name of the NLog config file "NLog.config".
        /// </summary>
        public static string NLogConfigFile  { get; } = "NLog.config";

        /// <summary>
        /// The name of the debug NLog config file "NLog.debug.config".
        /// </summary>
        public static string NLogDebugConfigFile { get; } = "NLog.debug.config";

        /// <summary>
        /// The path to the the plugins folder "Modules\Plugins".
        /// </summary>
        public static string PluginsFolderPath { get; } = Path.Combine(ModulesFolderPath, "Plugins");
    }
}
