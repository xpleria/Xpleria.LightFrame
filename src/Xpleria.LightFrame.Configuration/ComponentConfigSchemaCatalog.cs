// -------------------------------------------------------------------------------
// <copyright file="ComponentConfigSchemaCatalog.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Json.Schema;

/// <summary>
/// Loads optional, hand-authored JSON Schemas declared by component configuration metadata.
/// </summary>
public static class ComponentConfigSchemaCatalog
{
    /// <summary>
    /// Reads available schema resources for the given configs. Configs without a schema resource,
    /// or whose optional resource is absent, are omitted. A present resource must be a valid JSON
    /// Schema under its declared dialect (Draft 2020-12 when no dialect is declared), or the operation
    /// fails with component and resource context.
    /// </summary>
    /// <param name="componentConfigs">The component configs to inspect.</param>
    /// <returns>Schemas keyed by the settings type's full name.</returns>
    public static IDictionary<string, string> GetSchemaList(IEnumerable<IComponentConfig> componentConfigs)
    {
        ArgumentNullException.ThrowIfNull(componentConfigs);

        var schemas = new Dictionary<string, string>(StringComparer.Ordinal);
        var schemaOwners = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var componentConfig in componentConfigs)
        {
            var resourceName = componentConfig.SchemaResourceName;
            if (string.IsNullOrWhiteSpace(resourceName))
            {
                continue;
            }

            var assembly = componentConfig.GetType().Assembly;
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                // The schema is optional. A resource that is not present contributes no entry.
                continue;
            }

            using var reader = new StreamReader(stream);
            var schema = reader.ReadToEnd();
            ValidateSchema(schema, componentConfig, resourceName);

            var settingsType = componentConfig.SettingsType;
            var settingsTypeName = settingsType.FullName;
            if (string.IsNullOrWhiteSpace(settingsTypeName))
            {
                throw new InvalidOperationException(
                    $"Component config '{componentConfig.GetType().FullName}' declares JSON Schema resource '{resourceName}', but its settings type has no full name.");
            }

            var componentTypeName = componentConfig.GetType().FullName ?? componentConfig.GetType().Name;
            if (!schemas.TryAdd(settingsTypeName, schema))
            {
                throw new InvalidOperationException(
                    $"Component configs '{schemaOwners[settingsTypeName]}' and '{componentTypeName}' both declare JSON Schema resources for settings type '{settingsTypeName}'.");
            }

            schemaOwners.Add(settingsTypeName, componentTypeName);
        }

        return schemas;
    }

    private static void ValidateSchema(string schema, IComponentConfig componentConfig, string resourceName)
    {
        try
        {
            using var document = JsonDocument.Parse(schema);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("A component settings schema must have a JSON object at its root.");
            }

            var buildOptions = new BuildOptions
            {
                Dialect = Dialect.Draft202012,
                SchemaRegistry = new(),
            };
            _ = JsonSchema.Build(document.RootElement, buildOptions);
        }
        catch (Exception exception)
        {
            var settingsTypeName = componentConfig.SettingsType.FullName ?? componentConfig.SettingsType.Name;
            throw new InvalidOperationException(
                $"Invalid JSON Schema resource '{resourceName}' for component config '{componentConfig.GetType().FullName}' (settings type '{settingsTypeName}'). The resource must contain a valid JSON Schema.",
                exception);
        }
    }
}
