// -------------------------------------------------------------------------------
// <copyright file="ConstantsInternal.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using Mono.Options;
using Newtonsoft.Json;
using Xpleria.LightFrame.Logging;

/// <summary>
/// The default values for constants.
/// </summary>
internal class ConstantsInternal
{
    static ConstantsInternal()
    {
        var logger = LogFactory.GetLogger<ConstantsInternal>();
        var constantsFileName = "constants.json";
        var constantsOption = new OptionSet()
        {
            { "c|constants=", "The path to the constants file to be used.", value => constantsFileName = value },
        };
        try
        {
            constantsOption.Parse(Environment.GetCommandLineArgs());
            var constantsFile = Path.Combine(".", constantsFileName);
            if (File.Exists(constantsFile))
            {
                JsonConvert.DeserializeObject<ConstantsInternal>(File.ReadAllText(constantsFile));
            }
            else if (constantsFileName != "constants.json")
            {
                logger.Error("Constants file {file} not found.", constantsFileName);
            }
        }
        catch (Exception ex)
        {
            logger.Error(ex, "Error reading constants file: {message}", ex.Message);
        }
    }

    /// <summary>
    /// Gets the command line args for application instance.
    /// </summary>
    public static OptionSet ConstantsFileArgs { get; } = new OptionSet()
    {
        { "c|constants=", "The path to the constants file to be used.", value => { } },
    };

    /// <summary>
    /// Gets the command line args for application instance.
    /// </summary>
    public static OptionSet InstanceArgs { get; } = new OptionSet()
    {
        { "i|instance=", "The instance of the application.", value => { } },
    };

    /// <summary>
    /// Gets the name of the config folder "dev-config.json".
    /// </summary>
    [JsonProperty("applicationDevConfigFileName")]
    public static string ApplicationDevConfigFileName { get; private set; } = "dev-config.json";

    /// <summary>
    /// Gets the name of the config folder "user-settings.json".
    /// </summary>
    [JsonProperty("applicationUserSettingsFileName")]
    public static string ApplicationUserSettingsFileName { get; private set; } = "user-settings.json";

    /// <summary>
    /// Gets the name of the config folder.
    /// </summary>
    [JsonProperty("configFolderName")]
    public static string ConfigFolderName { get; private set; } = "Config";

    /// <summary>
    /// Gets the base path of the config folder.
    /// </summary>
    [JsonProperty("configFolderBasePath")]
    public static string ConfigFolderBasePath { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the name of the config folder "Config".
    /// </summary>
    public static string ConfigFolderPath { get; private set; } = Path.Combine(ConfigFolderBasePath, ConfigFolderName, GetInstanceFolder(Environment.GetCommandLineArgs()));

    /// <summary>
    /// Gets the name of the dependencies folder "Dependencies".
    /// </summary>
    [JsonProperty("dependenciesFolderName")]
    public static string DependenciesFolderName { get; private set; } = "Dependencies";

    /// <summary>
    /// Gets or sets the application instance.
    /// </summary>
    public static string Instance { get; set; } = GetInstance(Environment.GetCommandLineArgs());

    /// <summary>
    /// Gets the path to the modules folder "Modules".
    /// </summary>
    [JsonProperty("modulesFolderPath")]
    public static string ModulesFolderPath { get; private set; } = "Modules";

    /// <summary>
    /// Gets the name of the NLog config file "NLog.config".
    /// </summary>
    [JsonProperty("nlogConfigFile")]
    public static string NLogConfigFile => FixedConstants.NLogConfigFile;

    /// <summary>
    /// Gets the name of the debug NLog config file "NLog.debug.config".
    /// </summary>
    [JsonProperty("nlogDebugConfigFile")]
    public static string NLogDebugConfigFile => FixedConstants.NLogDebugConfigFile;

    /// <summary>
    /// Gets the path to the the plugins folder "Modules/Plugins".
    /// </summary>
    [JsonProperty("pluginsFolderPath")]
    public static string PluginsFolderPath { get; private set; } = Path.Combine("Modules", "Plugins");

    /// <summary>
    /// Gets the application instance.
    /// </summary>
    /// <param name="args">The command line arguments passed when starting the application. <see cref="Environment.GetCommandLineArgs"/>.</param>
    /// <returns>The application instance.</returns>
    private static string GetInstance(string[] args)
    {
        var instance = "default";
        new OptionSet()
        {
            { "i|instance=", "The instance of the application.", value => instance = value },
        }.Parse(args);

        return instance;
    }

    /// <summary>
    /// Gets the application instance.
    /// </summary>
    /// <param name="args">The command line arguments passed when starting the application. <see cref="Environment.GetCommandLineArgs"/>.</param>
    /// <returns>The application instance.</returns>
    private static string GetInstanceFolder(string[] args)
    {
        var instanceFolder = string.Empty;
        new OptionSet()
        {
            { "i|instance=", "The instance of the application.", value => instanceFolder = value },
        }.Parse(args);

        return instanceFolder;
    }
}