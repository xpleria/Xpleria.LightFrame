// -------------------------------------------------------------------------------
// <copyright file="ConstantsInitializer.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Logging;
using Mono.Options;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xpleria.LightFrame.Logging;

/// <summary>
/// Provides methods to initialize constants from a file or command line arguments.
/// </summary>
public static class ConstantsInitializer
{
    /// <summary>
    /// Comment- and trailing-comma-tolerant parsing, matching what the former Newtonsoft
    /// <c>JObject.Parse</c> accepted.
    /// </summary>
    private static readonly JsonDocumentOptions ReadDocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// Property names in a constants file match case-insensitively, as the former Newtonsoft
    /// <c>ToObject</c> binding did.
    /// </summary>
    private static readonly JsonNodeOptions ReadNodeOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Binding options for <see cref="ConstantsConfig"/>: case-insensitive, like the former Newtonsoft binding.
    /// </summary>
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Maps a constants-file JSON property name to its <c>LightFrame:</c> configuration key suffix.
    /// Keys absent from this map are ignored when building configuration.
    /// </summary>
    private static readonly Dictionary<string, string> JsonPropertyToConfigKey = new(StringComparer.OrdinalIgnoreCase)
    {
        ["applicationDevConfigFileName"] = "ApplicationDevConfigFileName",
        ["applicationUserSettingsFileName"] = "ApplicationUserSettingsFileName",
        ["configFolderName"] = "ConfigFolderName",
        ["configFolderBasePath"] = "ConfigFolderBasePath",
        ["dependenciesFolderName"] = "DependenciesFolderName",
        ["modulesFolderPath"] = "ModulesFolderPath",
        ["pluginsFolderPath"] = "PluginsFolderPath",
        ["instance"] = "Instance",
    };

    /// <summary>
    /// Loads a ConstantsConfig from the specified file path. Returns null on error (logged).
    /// Keys not present in the file keep their ConstantsConfig defaults.
    /// </summary>
    /// <param name="path">The path to the constants file.</param>
    /// <returns>The loaded ConstantsConfig or null if an error occurs.</returns>
    public static ConstantsConfig? LoadFromFile(string? path)
    {
        var root = LoadJson(path);
        return root?.Deserialize<ConstantsConfig>(ReadOptions);
    }

    /// <summary>
    /// Loads a constants file and returns only the configuration keys it explicitly sets, mapped
    /// to their <c>LightFrame:</c> configuration keys. Unlike <see cref="LoadFromFile"/>, keys the
    /// file omits are absent from the result, so they cannot override other configuration sources
    /// with ConstantsConfig defaults.
    /// </summary>
    /// <param name="path">The path to the constants file.</param>
    /// <returns>The key/value pairs the file sets, or null if an error occurs.</returns>
    public static IReadOnlyDictionary<string, string?>? LoadSettingsFromFile(string? path)
    {
        var root = LoadJson(path);
        if (root is null)
        {
            return null;
        }

        var settings = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var property in root)
        {
            if (JsonPropertyToConfigKey.TryGetValue(property.Key, out var configKey))
            {
                // A JSON null becomes an empty string, as the Newtonsoft JValue reading did.
                settings["LightFrame:" + configKey] = property.Value?.ToString() ?? string.Empty;
            }
        }

        return settings;
    }

    /// <summary>
    /// Reads and parses a constants file. Returns null (logging the reason) when the path is
    /// empty, the file is missing, or the JSON is invalid.
    /// </summary>
    /// <param name="path">The path to the constants file.</param>
    /// <returns>The parsed JSON object, or null if an error occurs.</returns>
    private static JsonObject? LoadJson(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var logger = LogFactory.GetLogger(typeof(ConstantsInitializer).FullName ?? typeof(ConstantsInitializer).Name);

        try
        {
            var resolved = Path.IsPathRooted(path) ? path : Path.Combine(Environment.CurrentDirectory, path);
            if (!File.Exists(resolved))
            {
                logger.LogError("Constants file {File} not found.", path);
                return null;
            }

            var json = File.ReadAllText(resolved);
            return JsonNode.Parse(json, ReadNodeOptions, ReadDocumentOptions) as JsonObject
                ?? throw new JsonException("The constants file must contain a JSON object.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error reading constants file: {Message}", ex.Message);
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