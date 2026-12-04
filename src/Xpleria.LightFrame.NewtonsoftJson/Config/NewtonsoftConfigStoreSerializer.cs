// -------------------------------------------------------------------------------
// <copyright file="NewtonsoftConfigStoreSerializer.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System.Diagnostics.CodeAnalysis;
using Newtonsoft.Json;

/// <summary>
/// Reads and writes the legacy <c>dev-config.json</c> / <c>user-settings.json</c> stores with
/// Newtonsoft.Json and <see cref="JsonSettings.SerializerSettings"/> — the exact format the core
/// package wrote before the legacy model moved into this package.
/// </summary>
public sealed class NewtonsoftConfigStoreSerializer : IConfigStoreSerializer
{
    /// <inheritdoc/>
    public IConfigStore CreateEmpty() => new ConfigStore();

    /// <inheritdoc/>
    public bool TryDeserialize(string content, [NotNullWhen(true)] out IConfigStore? store)
    {
        try
        {
            store = JsonConvert.DeserializeObject<ConfigStore>(content, JsonSettings.SerializerSettings) ?? new ConfigStore();
            return true;
        }
        catch (JsonException)
        {
            store = null;
            return false;
        }
    }

    /// <inheritdoc/>
    public string Serialize(IConfigStore store)
    {
        try
        {
            return JsonConvert.SerializeObject(store, Formatting.Indented, JsonSettings.SerializerSettings);
        }
        catch (JsonSerializationException e)
        {
            throw new ConfigStoreSerializationException("Unable to serialize configuration. Possible module/plugin version mismatch.", e);
        }
    }
}
