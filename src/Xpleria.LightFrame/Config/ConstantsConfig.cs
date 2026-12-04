// -------------------------------------------------------------------------------
// <copyright file="ConstantsConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System.Text.Json.Serialization;

/// <summary>
/// POCO that represents configurable constants. Defaults are defined here.
/// </summary>
public class ConstantsConfig
{
    /// <summary>
    /// Gets or sets the name of the config folder "dev-config.json".
    /// </summary>
    [JsonPropertyName("applicationDevConfigFileName")]
    public string ApplicationDevConfigFileName { get; set; } = "dev-config.json";

    /// <summary>
    /// Gets or sets the name of the config folder "user-settings.json".
    /// </summary>
    [JsonPropertyName("applicationUserSettingsFileName")]
    public string ApplicationUserSettingsFileName { get; set; } = "user-settings.json";

    /// <summary>
    /// Gets or sets the name of the config folder.
    /// </summary>
    [JsonPropertyName("configFolderName")]
    public string ConfigFolderName { get; set; } = "Config";

    /// <summary>
    /// Gets or sets the base path of the config folder.
    /// </summary>
    [JsonPropertyName("configFolderBasePath")]
    public string ConfigFolderBasePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the dependencies folder "Dependencies".
    /// </summary>
    [JsonPropertyName("dependenciesFolderName")]
    public string DependenciesFolderName { get; set; } = "Dependencies";

    /// <summary>
    /// Gets or sets the path to the modules folder "Modules".
    /// </summary>
    [JsonPropertyName("modulesFolderPath")]
    public string ModulesFolderPath { get; set; } = "Modules";

    /// <summary>
        /// Gets or sets the path to the the plugins folder "Modules/Plugins".
        /// </summary>
        [JsonPropertyName("pluginsFolderPath")]
        public string PluginsFolderPath { get; set; } = System.IO.Path.Combine("Modules", "Plugins");

        /// <summary>
                /// Gets or sets the application instance name.
                /// </summary>
                [JsonPropertyName("instance")]
                public string Instance { get; set; } = string.Empty;
    }