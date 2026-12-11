// -------------------------------------------------------------------------------
// <copyright file="ILightFramePaths.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

/// <summary>
/// Single writer for all framework path resolution. Sourced from IConfiguration,
/// never from Environment.GetCommandLineArgs() or static Constants.
/// </summary>
public interface ILightFramePaths
{
    /// <summary>
    /// Gets the base path for the config folder.
    /// </summary>
    string ConfigFolderBasePath { get; }

    /// <summary>
    /// Gets the name of the config folder.
    /// </summary>
    string ConfigFolderName { get; }

    /// <summary>
    /// Gets the full config folder path (base + folder + instance).
    /// </summary>
    string ConfigFolderPath { get; }

    /// <summary>
    /// Gets the application instance name.
    /// </summary>
    string Instance { get; }

    /// <summary>
    /// Gets the instance folder name (same as Instance for now, but separate for extensibility).
    /// </summary>
    string InstanceFolderName { get; }

    /// <summary>
    /// Gets the modules folder path.
    /// </summary>
    string ModulesFolderPath { get; }

    /// <summary>
    /// Gets the plugins folder path.
    /// </summary>
    string PluginsFolderPath { get; }

    /// <summary>
    /// Gets the dependencies folder name.
    /// </summary>
    string DependenciesFolderName { get; }

    /// <summary>
    /// Gets the dev config file name.
    /// </summary>
    string ApplicationDevConfigFileName { get; }

    /// <summary>
    /// Gets the user settings file name.
    /// </summary>
    string ApplicationUserSettingsFileName { get; }
}