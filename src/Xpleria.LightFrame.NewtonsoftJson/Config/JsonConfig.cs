// -------------------------------------------------------------------------------
// <copyright file="JsonConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json;

/// <summary>
/// The abstract class for application JSON config.
/// </summary>
public abstract class JsonConfig : IJsonConfig
{
    private string schema = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonConfig"/> class.
    /// </summary>
    protected JsonConfig()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonConfig"/> class.
    /// </summary>
    /// <param name="schemaFileName">The fully qualified name of the file that contains the schema.
    /// It is assumed that the file is embedded in the same assembly as the derived class of
    /// <see cref="JsonConfig"/>.</param>
    protected JsonConfig(string schemaFileName)
        : this(schemaFileName, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonConfig"/> class.
    /// </summary>
    /// <param name="schemaFileName">The fully qualified name of the file that contains the schema.
    /// It is assumed that the file is embedded in the given assembly.</param>
    /// <param name="assembly">The assembly in which the config file is embedded.</param>
    protected JsonConfig(string schemaFileName, Assembly? assembly)
    {
        assembly ??= this.GetType().Assembly;

        using var stream = assembly.GetManifestResourceStream(schemaFileName) ?? throw new InvalidOperationException($"The JSON Schema file does not exist: {schemaFileName}");
        using var reader = new StreamReader(stream);
        this.schema = reader.ReadToEnd();
    }

    /// <inheritdoc/>
    public event EventHandler<ConfigUpdatedEventArgs>? ConfigUpdated;

    /// <inheritdoc/>
#pragma warning disable S2292 // The backing field allows resource initialization without virtual setter dispatch.
    [JsonIgnore]
    public virtual string Schema
    {
        get => this.schema;
        set => this.schema = value;
    }
#pragma warning restore S2292

    /// <summary>
    /// Gets the application dev config from the dev config file.
    /// </summary>
    /// <typeparam name="TJsonConfig">The type of the JSON config object.</typeparam>
    /// <param name="filePath">The full path to the JSON config file.</param>
    /// <returns>The application dev config.</returns>
    public static TJsonConfig GetJsonConfig<TJsonConfig>(string filePath)
        where TJsonConfig : JsonConfig, new()
    {
        var jsonConfig = new TJsonConfig();
        var folder = Path.GetDirectoryName(filePath);
        if (folder is not null)
        {
            Directory.CreateDirectory(folder);
        }

        if (!File.Exists(filePath))
        {
            return new TJsonConfig();
        }

        var configString = string.Empty;

        using (var stream = File.OpenRead(filePath))
        using (var reader = new StreamReader(stream))
        {
            configString = reader.ReadToEnd();
        }

        var configStore = new ConfigStore();
        if (!string.IsNullOrEmpty(configString))
        {
            configStore = JsonConvert.DeserializeObject<ConfigStore>(configString);
        }

        var assemblyQualifiedName = jsonConfig.GetType().AssemblyQualifiedName;
        if (assemblyQualifiedName is null)
        {
            return jsonConfig;
        }


        // Preserve the existing default-config constructor evaluation; TJsonConfig may have constructor side effects.
        _ = new ComponentConfig<TJsonConfig, EmptyJsonConfig>();

        if (configStore?.List.ContainsKey(assemblyQualifiedName) == true)
        {
            jsonConfig = configStore.List[assemblyQualifiedName] as TJsonConfig;
        }
        else if (!string.Equals(jsonConfig.GetType().FullName, typeof(EmptyJsonConfig).FullName, StringComparison.Ordinal)
            && configStore is not null
            && TryGetLegacyConfig<TJsonConfig>(configStore, assemblyQualifiedName, out var legacyJsonConfig))
        {
            jsonConfig = legacyJsonConfig;
        }

        return jsonConfig ?? new TJsonConfig();
    }

    private static bool TryGetLegacyConfig<TJsonConfig>(ConfigStore configStore, string assemblyQualifiedName, out TJsonConfig? legacyJsonConfig)
        where TJsonConfig : JsonConfig
    {
        var assemblyInfo = assemblyQualifiedName.Split(',');
        var keysFound = configStore.List.Keys
            .Where(aqn => aqn.Split(',')[0].Equals(assemblyInfo[0], StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (keysFound.Length > 1)
        {
            var matchingKeys = string.Join(
                Environment.NewLine,
                keysFound
                    .OrderBy(key => key, StringComparer.Ordinal)
                    .Select(key => $"  - {JsonConvert.ToString(key)}"));
            throw new InvalidOperationException(
                $"Multiple legacy config keys match type '{assemblyInfo[0]}':{Environment.NewLine}" +
                $"{matchingKeys}{Environment.NewLine}" +
                $"Keep one matching key or use the exact key '{assemblyQualifiedName}'.");
        }

        if (keysFound.Length == 1)
        {
            // Retain legacy keys for now; cleanup semantics remain open (see agent-docs/Warning-Cleanup-OpenItems.md §2).
            legacyJsonConfig = configStore.List[keysFound[0]] as TJsonConfig;
            return true;
        }

        legacyJsonConfig = null;
        return false;
    }

    /// <inheritdoc/>
    public virtual void ResetToDefaults()
    {
    }

    /// <inheritdoc/>
    public virtual string Serialize() => JsonConvert.SerializeObject(this);

    /// <inheritdoc/>
    public virtual IJsonConfig UpdateConfig(string updatedJsonConfig)
    {
        JsonConvert.PopulateObject(updatedJsonConfig, this);

        foreach (var subscriber in (this.ConfigUpdated?.GetInvocationList() ?? []).Cast<EventHandler<ConfigUpdatedEventArgs>>())
        {
            _ = Task.Run(() =>
            {
                try
                {
                    subscriber.Invoke(this, new ConfigUpdatedEventArgs(this));
                }
                catch (Exception e)
                {
                    Console.WriteLine(e.Message);
                    throw;
                }
            });
        }

        return this;
    }
}