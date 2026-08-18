// -------------------------------------------------------------------------------
// <copyright file="Constants.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.IO;
using Mono.Options;
using Xpleria.LightFrame.Config;

/// <summary>
/// A static holder for framework constants. Backed by a <see cref="ConstantsConfig"/> POCO.
/// Defaults live in the POCO. Call <see cref="Initialize(ConstantsConfig?)"/> early from your
/// application startup (for example, ServiceFactory.Run) to apply values from a constants file.
///
/// Risks: do not rely on implicit static initialization. Initialization must be explicit and is a
/// one-time operation (first call wins). Initialization swallows file/JSON errors — they are logged.
/// </summary>
public static class Constants
{
#if NET9_0_OR_GREATER
    private static readonly Lock SyncLock = new();
#endif
#if !NET9_0_OR_GREATER
    private static readonly object SyncLock = new();
#endif

    private static ConstantsConfig current = new();
    private static bool isInitialized = false;

    /// <summary>
    /// Gets the OptionSet for parsing the constants file path from command line args (-c|--constants).
    /// Kept for compatibility with existing command line parsing.
    /// </summary>
    public static OptionSet ConstantsFileArgs { get; } = new OptionSet()
    {
        { "c|constants=", "The path to the constants file to be used.", value => { } },
    };

    /// <summary>
    /// Gets the OptionSet for parsing the instance argument (-i|--instance).
    /// </summary>
    public static OptionSet InstanceArgs { get; } = new OptionSet()
    {
        { "i|instance=", "The instance of the application.", value => { } },
    };

    /// <summary>
    /// Gets the POCO currently in use. This will be the defaults until Initialize is called.
    /// </summary>
    public static ConstantsConfig Current
    {
        get
        {
            lock (SyncLock)
            {
                return current;
            }
        }
    }

    /// <summary>
    /// Gets the name of the config file for developer overrides.
    /// </summary>
    public static string ApplicationDevConfigFileName => Current.ApplicationDevConfigFileName;

    /// <summary>
    /// Gets the name of the config file for user settings.
    /// </summary>
    public static string ApplicationUserSettingsFileName => Current.ApplicationUserSettingsFileName;

    /// <summary>
    /// Gets the base directory of the application.
    /// </summary>
    public static string BaseDirectory => FixedConstants.BaseDirectory;

    /// <summary>
    /// Gets the config folder path (base + folder + instance).
    /// </summary>
    public static string ConfigFolderPath => Path.Combine(Current.ConfigFolderBasePath, Current.ConfigFolderName, InstanceFolderName);

    /// <summary>
    /// Gets the dependencies folder name.
    /// </summary>
    public static string DependenciesFolderName => Current.DependenciesFolderName;

    /// <summary>
    /// Gets or sets the application instance.
    /// </summary>
    public static string Instance { get; set; } = GetInstance(Environment.GetCommandLineArgs());

    /// <summary>
    /// Gets the name of the instance folder.
    /// </summary>
    public static string InstanceFolderName => GetInstanceFolder(Environment.GetCommandLineArgs());

    /// <summary>
    /// Gets the modules folder path.
    /// </summary>
    public static string ModulesFolderPath => Current.ModulesFolderPath;

    /// <summary>
    /// Gets the NLog config file name.
    /// </summary>
    public static string NLogConfigFile => FixedConstants.NLogConfigFile;

    /// <summary>
    /// Gets the NLog debug config file name.
    /// </summary>
    public static string NLogDebugConfigFile => FixedConstants.NLogDebugConfigFile;

    /// <summary>
    /// Gets the plugins folder path.
    /// </summary>
    public static string PluginsFolderPath => Current.PluginsFolderPath;

    /// <summary>
    /// Initialize constants from a POCO. This method is thread-safe and first-call wins.
    /// Pass the POCO returned from <see cref="ConstantsInitializer.LoadFromFile(string)"/>
    /// or <see cref="ConstantsInitializer.CreateFromArgs(string[])"/>.
    /// </summary>
    /// <param name="config">The configuration POCO to apply. If null, current values are left as-is.</param>
    public static void Initialize(ConstantsConfig? config)
    {
        if (config == null)
        {
            return;
        }

        lock (SyncLock)
        {
            // first-call wins; if already set to something else, leave it
            if (isInitialized)
            {
                return;
            }

            current = config;
            isInitialized = true;
        }
    }

    /// <summary>
    /// Reset constants to defaults for tests.
    /// </summary>
    public static void ResetForTests()
    {
        lock (SyncLock)
        {
            isInitialized = false;
            current = new ConstantsConfig();
        }
    }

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