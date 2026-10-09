// -------------------------------------------------------------------------------
// <copyright file="ConstantsConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using Newtonsoft.Json;

/// <summary>
/// POCO that represents configurable constants. Defaults are defined here.
/// </summary>
public class ConstantsConfig
{
    /// <summary>
    /// Gets or sets the name of the config folder "dev-config.json".
    /// </summary>
    [JsonProperty("applicationDevConfigFileName")]
    public string ApplicationDevConfigFileName { get; set; } = "dev-config.json";

    /// <summary>
    /// Gets or sets the name of the config folder "user-settings.json".
    /// </summary>
    [JsonProperty("applicationUserSettingsFileName")]
    public string ApplicationUserSettingsFileName { get; set; } = "user-settings.json";

    /// <summary>
    /// Gets or sets the name of the config folder.
    /// </summary>
    [JsonProperty("configFolderName")]
    public string ConfigFolderName { get; set; } = "Config";

    /// <summary>
    /// Gets or sets the base path of the config folder.
    /// </summary>
    [JsonProperty("configFolderBasePath")]
    public string ConfigFolderBasePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the dependencies folder "Dependencies".
    /// </summary>
    [JsonProperty("dependenciesFolderName")]
    public string DependenciesFolderName { get; set; } = "Dependencies";

    /// <summary>
    /// Gets or sets the path to the modules folder "Modules".
    /// </summary>
    [JsonProperty("modulesFolderPath")]
    public string ModulesFolderPath { get; set; } = "Modules";

    /// <summary>
        /// Gets or sets the path to the the plugins folder "Modules/Plugins".
        /// </summary>
        [JsonProperty("pluginsFolderPath")]
        public string PluginsFolderPath { get; set; } = System.IO.Path.Combine("Modules", "Plugins");

        /// <summary>
                /// Gets or sets the application instance name.
                /// </summary>
                [JsonProperty("instance")]
                public string Instance { get; set; } = string.Empty;
    }