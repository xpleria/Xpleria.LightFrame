// -------------------------------------------------------------------------------
// <copyright file="ConstantsInitializer.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System;
using System.IO;
using Microsoft.Extensions.Logging;
using Mono.Options;
using Newtonsoft.Json;
using Xpleria.LightFrame.Logging;

/// <summary>
/// Provides methods to initialize constants from a file or command line arguments.
/// </summary>
public class ConstantsInitializer
{
    /// <summary>
    /// Loads a ConstantsConfig from the specified file path. Returns null on error (logged).
    /// </summary>
    /// <param name="path">The path to the constants file.</param>
    /// <returns>The loaded ConstantsConfig or null if an error occurs.</returns>
    public static ConstantsConfig? LoadFromFile(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var logger = LogFactory.GetLogger<ConstantsInitializer>();

        try
        {
            var resolved = Path.IsPathRooted(path) ? path : Path.Combine(Environment.CurrentDirectory, path);
            if (!File.Exists(resolved))
            {
                logger.LogError("Constants file {file} not found.", path);
                return null;
            }

            var json = File.ReadAllText(resolved);
            var cfg = JsonConvert.DeserializeObject<ConstantsConfig>(json);
            return cfg;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error reading constants file: {message}", ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Parses args to find a constants file (-c/--constants) and loads it. Returns null if not found or on error.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The loaded ConstantsConfig or null if an error occurs.</returns>
    public static ConstantsConfig? CreateFromArgs(string[]? args)
    {
        args ??= Environment.GetCommandLineArgs();
        string? file = null;
        var opt = new OptionSet()
        {
            { "c|constants=", "The path to the constants file to be used.", v => file = v },
        };

        try
        {
            opt.Parse(args);
        }
        catch
        {
            // ignore parse errors, we'll return null
        }

        return LoadFromFile(file);
    }

    /// <summary>
    /// Auto-load using explicit path first, otherwise parse args.
    /// </summary>
    /// <param name="explicitPath">The explicit path to the constants file.</param>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The loaded ConstantsConfig or null if an error occurs.</returns>
    public static ConstantsConfig? AutoLoad(string? explicitPath, string[]? args)
    {
        if (!string.IsNullOrEmpty(explicitPath))
        {
            var cfg = LoadFromFile(explicitPath);
            if (cfg != null)
            {
                return cfg;
            }
        }

        return CreateFromArgs(args);
    }
}