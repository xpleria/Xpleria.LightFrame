// -------------------------------------------------------------------------------
// <copyright file="LegacyJsonConfigConverterTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using Newtonsoft.Json;
using Xpleria.LightFrame.Config;
using Xunit;

/// <summary>
/// Tests the legacy JSON config converter's type rehydration and file lookup.
/// </summary>
public sealed class LegacyJsonConfigConverterTests
{
    /// <summary>
    /// Verifies a camel-cased assembly-qualified store key still restores its config value.
    /// </summary>
    [Fact]
    public void GetJsonConfig_CamelCasedTypeKey_RestoresTheSavedValue()
    {
        var key = typeof(ConverterProbeConfig).AssemblyQualifiedName!;
        var original = new ConfigStore();
        original.List.Add(key, new ConverterProbeConfig { Value = "retained" });

        var json = JsonConvert.SerializeObject(original, JsonSettings.SerializerSettings);
        var deserialized = JsonConvert.DeserializeObject<ConfigStore>(json, JsonSettings.SerializerSettings);

        Assert.NotNull(deserialized);
        var entry = Assert.Single(deserialized.List);
        Assert.IsType<ConverterProbeConfig>(entry.Value);

        var path = Path.Combine(Path.GetTempPath(), "lf-json-config-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, json);
            var loaded = JsonConfig.GetJsonConfig<ConverterProbeConfig>(path);
            Assert.Equal("retained", loaded.Value);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Verifies ambiguous legacy keys are rejected instead of selecting one by enumeration order.
    /// </summary>
    [Fact]
    public void GetJsonConfig_AmbiguousLegacyTypeKeys_ThrowsWithCandidates()
    {
        var assemblyQualifiedName = typeof(ConverterProbeConfig).AssemblyQualifiedName!;
        var typeNameEnd = assemblyQualifiedName.IndexOf(',');
        var typeName = assemblyQualifiedName[..typeNameEnd];
        var fallbackTypeName = char.ToLowerInvariant(typeName[0]) + typeName[1..];
        var assemblyIdentity = assemblyQualifiedName[(typeNameEnd + 1)..].Trim();
        var assemblyNameEnd = assemblyIdentity.IndexOf(',');
        var assemblyName = assemblyIdentity[..assemblyNameEnd];
        var firstKey = $"{fallbackTypeName}, {assemblyIdentity}";
        var secondKey = $"{fallbackTypeName}, {assemblyName}";

        var json = new Newtonsoft.Json.Linq.JObject
        {
            ["list"] = new Newtonsoft.Json.Linq.JObject
            {
                [firstKey] = new Newtonsoft.Json.Linq.JObject(),
                [secondKey] = new Newtonsoft.Json.Linq.JObject(),
            },
        }.ToString(Newtonsoft.Json.Formatting.None);

        var path = Path.Combine(Path.GetTempPath(), "lf-json-config-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, json);
            var exception = Assert.Throws<InvalidOperationException>(
                () => JsonConfig.GetJsonConfig<ConverterProbeConfig>(path));
            Assert.Contains(firstKey, exception.Message);
            Assert.Contains(secondKey, exception.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// Verifies an exact assembly-qualified key takes precedence over a case-insensitive fallback key.
    /// </summary>
    [Fact]
    public void GetJsonConfig_ExactAssemblyQualifiedKey_TakesPrecedenceOverFallback()
    {
        var assemblyQualifiedName = typeof(ConverterProbeConfig).AssemblyQualifiedName!;
        var typeNameEnd = assemblyQualifiedName.IndexOf(',');
        var typeName = assemblyQualifiedName[..typeNameEnd];
        var fallbackTypeName = char.ToLowerInvariant(typeName[0]) + typeName[1..];
        var assemblyIdentity = assemblyQualifiedName[(typeNameEnd + 1)..].Trim();
        var fallbackKey = $"{fallbackTypeName}, {assemblyIdentity}";
        var json = new Newtonsoft.Json.Linq.JObject
        {
            ["list"] = new Newtonsoft.Json.Linq.JObject
            {
                [assemblyQualifiedName] = new Newtonsoft.Json.Linq.JObject { ["Value"] = "exact" },
                [fallbackKey] = new Newtonsoft.Json.Linq.JObject { ["Value"] = "fallback" },
            },
        }.ToString(Newtonsoft.Json.Formatting.None);

        var path = Path.Combine(Path.GetTempPath(), "lf-json-config-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path, json);
            var loaded = JsonConfig.GetJsonConfig<ConverterProbeConfig>(path);
            Assert.Equal("exact", loaded.Value);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class ConverterProbeConfig : JsonConfig
    {
        public string Value { get; set; } = string.Empty;
    }
}
