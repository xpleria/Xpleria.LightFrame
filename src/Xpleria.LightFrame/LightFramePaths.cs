// -------------------------------------------------------------------------------
// <copyright file="LightFramePaths.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using System.IO;
using Xpleria.LightFrame.Config;

/// <summary>
/// Implementation of <see cref="ILightFramePaths"/> that reads from IConfiguration.
/// Uses ConstantsConfig as the defaults section name.
/// </summary>
public sealed class LightFramePaths : ILightFramePaths
{
    private readonly IConfiguration configuration;
    private readonly ConstantsConfig defaults;

    /// <summary>
    /// Initializes a new instance of the <see cref="LightFramePaths"/> class.
    /// </summary>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="defaults">Optional defaults; if null, uses ConstantsConfig defaults.</param>
    public LightFramePaths(IConfiguration configuration, ConstantsConfig? defaults = null)
    {
        this.configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        this.defaults = defaults ?? new ConstantsConfig();
    }

    /// <inheritdoc/>
    public string ConfigFolderBasePath => this.configuration["LightFrame:ConfigFolderBasePath"] ?? this.defaults.ConfigFolderBasePath;

    /// <inheritdoc/>
    public string ConfigFolderName => this.configuration["LightFrame:ConfigFolderName"] ?? this.defaults.ConfigFolderName;

    /// <inheritdoc/>
    public string ConfigFolderPath => Path.Combine(this.ConfigFolderBasePath, this.ConfigFolderName, this.InstanceFolderName);

    /// <inheritdoc/>
    public string Instance => string.IsNullOrEmpty(this.configuration["LightFrame:Instance"]) 
        ? (string.IsNullOrEmpty(this.configuration["Instance"]) 
            ? (string.IsNullOrEmpty(this.defaults.Instance) ? "default" : this.defaults.Instance)
            : this.configuration["Instance"])
        : this.configuration["LightFrame:Instance"];

    /// <inheritdoc/>
    public string InstanceFolderName => this.configuration["LightFrame:Instance"] ?? this.configuration["Instance"] ?? this.defaults.Instance ?? string.Empty;

    /// <inheritdoc/>
    public string ModulesFolderPath => this.configuration["LightFrame:ModulesFolderPath"] ?? this.defaults.ModulesFolderPath;

    /// <inheritdoc/>
    public string PluginsFolderPath => this.configuration["LightFrame:PluginsFolderPath"] ?? this.defaults.PluginsFolderPath;

    /// <inheritdoc/>
    public string DependenciesFolderName => this.configuration["LightFrame:DependenciesFolderName"] ?? this.defaults.DependenciesFolderName;

    /// <inheritdoc/>
    public string ApplicationDevConfigFileName => this.configuration["LightFrame:ApplicationDevConfigFileName"] ?? this.defaults.ApplicationDevConfigFileName;

    /// <inheritdoc/>
    public string ApplicationUserSettingsFileName => this.configuration["LightFrame:ApplicationUserSettingsFileName"] ?? this.defaults.ApplicationUserSettingsFileName;
}