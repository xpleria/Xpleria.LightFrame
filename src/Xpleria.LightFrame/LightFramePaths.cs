// -------------------------------------------------------------------------------
// <copyright file="LightFramePaths.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.IO;
using System.Text.RegularExpressions;
using Xpleria.LightFrame.Config;

/// <summary>
/// Implementation of <see cref="ILightFramePaths"/> that reads from IConfiguration.
/// Uses ConstantsConfig as the defaults section name.
/// </summary>
/// <remarks>
/// Every key is read from the <c>LightFrame:</c> section first, then from its unprefixed name.
/// The unprefixed fallback exists because the environment-variable provider is registered with
/// the <c>LightFrame_</c> prefix (<c>LightFrame_ModulesFolderPath</c> maps to the unprefixed
/// <c>ModulesFolderPath</c>) and because the raw command-line fallback
/// (<c>--ModulesFolderPath=x</c>) also lands on unprefixed keys. All keys share the same
/// lookup order; no key is special-cased.
/// </remarks>
public sealed class LightFramePaths : ILightFramePaths
{
    private static readonly Regex InstanceNamePattern = new(@"^[A-Za-z0-9._-]{1,64}$", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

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
    public string ConfigFolderBasePath => ContentRootResolver.ResolveConfigFolderBasePath(
        this.configuration["LightFrame:ConfigFolderBasePath"] ?? this.configuration["ConfigFolderBasePath"] ?? this.defaults.ConfigFolderBasePath,
        this.configuration[HostDefaults.ContentRootKey],
        Directory.GetCurrentDirectory(),
        Environment.SystemDirectory,
        AppContext.BaseDirectory,
        OperatingSystem.IsWindows());

    /// <inheritdoc/>
    public string ConfigFolderName => this.configuration["LightFrame:ConfigFolderName"] ?? this.configuration["ConfigFolderName"] ?? this.defaults.ConfigFolderName;

    /// <inheritdoc/>
    public string ConfigFolderPath => Path.Combine(this.ConfigFolderBasePath, this.ConfigFolderName, this.InstanceFolderName);

    /// <inheritdoc/>
    public string Instance
    {
        get
        {
            var configured = this.configuration["LightFrame:Instance"];
            if (!string.IsNullOrEmpty(configured))
            {
                return ValidateInstanceName(configured);
            }

            var unprefixed = this.configuration["Instance"];
            if (!string.IsNullOrEmpty(unprefixed))
            {
                return ValidateInstanceName(unprefixed);
            }

            return string.IsNullOrEmpty(this.defaults.Instance) ? "default" : this.defaults.Instance;
        }
    }

    /// <inheritdoc/>
    public string InstanceFolderName => ValidateInstanceName(this.configuration["LightFrame:Instance"] ?? this.configuration["Instance"] ?? this.defaults.Instance ?? string.Empty);

    /// <summary>
    /// Validates the resolved instance name. The name becomes a path segment in both the
    /// single-instance lock file and the config folder, so an unsanitized value (e.g.
    /// <c>--instance=../x</c>) escapes both. The legal shape is <c>[A-Za-z0-9._-]{1,64}</c>,
    /// with <c>..</c> rejected explicitly (the pattern alone would admit it); an empty value
    /// (no instance) passes. Violations fail fast at composition.
    /// </summary>
    /// <param name="instanceName">The resolved instance name.</param>
    /// <returns>The validated name, unchanged.</returns>
    private static string ValidateInstanceName(string instanceName)
    {
        if (string.IsNullOrEmpty(instanceName))
        {
            return instanceName;
        }

        if (string.Equals(instanceName, "..", StringComparison.Ordinal) || !InstanceNamePattern.IsMatch(instanceName))
        {
            throw new InvalidOperationException(
                $"The instance name '{instanceName}' is not a valid path segment (allowed: 1-64 characters of letters, digits, '.', '_' and '-', and not '..').");
        }

        return instanceName;
    }

    /// <inheritdoc/>
    public string ModulesFolderPath => this.configuration["LightFrame:ModulesFolderPath"] ?? this.configuration["ModulesFolderPath"] ?? this.defaults.ModulesFolderPath;

    /// <inheritdoc/>
    public string PluginsFolderPath => this.configuration["LightFrame:PluginsFolderPath"] ?? this.configuration["PluginsFolderPath"] ?? this.defaults.PluginsFolderPath;

    /// <inheritdoc/>
    public string DependenciesFolderName => this.configuration["LightFrame:DependenciesFolderName"] ?? this.configuration["DependenciesFolderName"] ?? this.defaults.DependenciesFolderName;

    /// <inheritdoc/>
    public string ApplicationDevConfigFileName => this.configuration["LightFrame:ApplicationDevConfigFileName"] ?? this.configuration["ApplicationDevConfigFileName"] ?? this.defaults.ApplicationDevConfigFileName;

    /// <inheritdoc/>
    public string ApplicationUserSettingsFileName => this.configuration["LightFrame:ApplicationUserSettingsFileName"] ?? this.configuration["ApplicationUserSettingsFileName"] ?? this.defaults.ApplicationUserSettingsFileName;
}