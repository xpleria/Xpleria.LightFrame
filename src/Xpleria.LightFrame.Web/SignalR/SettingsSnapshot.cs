// -------------------------------------------------------------------------------
// <copyright file="SettingsSnapshot.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.SignalR;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Configuration;

/// <summary>
/// The <c>SettingsUpdated</c> payload the settings hub sends to a client on connect: the current
/// values of every user-editable settings object, keyed by its settings type name — the same key
/// <c>GetSchemaList</c>, <c>UpdateSettings</c> and <c>SettingsChanged</c> use. Serialized as
/// <c>{ "list": { "&lt;key&gt;": { ...settings } } }</c>.
/// </summary>
/// <param name="List">The settings values by key.</param>
public sealed record SettingsSnapshot(IReadOnlyDictionary<string, JsonNode?> List)
{
    /// <summary>
    /// The legacy <c>IJsonConfig.Schema</c> member, which is metadata, not a setting.
    /// </summary>
    private const string SchemaPropertyName = "schema";

    private static readonly Action<ILogger, string, Exception?> LogSkippedEntry = LoggerMessage.Define<string>(
        LogLevel.Warning, new EventId(1, "SettingsSnapshotEntrySkipped"), "Could not serialize settings entry {Key}; skipping it.");

    /// <summary>
    /// Builds the snapshot from the legacy user-settings store (when one is in use) and the
    /// user-editable component configs (when the configuration system is composed). A component
    /// config wins over a legacy entry with the same key, as in <c>GetSchemaList</c>.
    /// </summary>
    /// <param name="applicationContext">The application context: its legacy store and service provider.</param>
    /// <param name="componentConfigs">The registered component configs, if any.</param>
    /// <returns>The snapshot.</returns>
    public static SettingsSnapshot Create(IApplicationContext applicationContext, IEnumerable<IComponentConfig>? componentConfigs)
    {
        ArgumentNullException.ThrowIfNull(applicationContext);

        var services = applicationContext.ServiceProvider;
        var options = services.GetService<IOptions<JsonHubProtocolOptions>>()?.Value.PayloadSerializerOptions
            ?? new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var list = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        var logger = services.GetService<ILoggerFactory>()?.CreateLogger(typeof(SettingsSnapshot).FullName!);

        IEnumerable<KeyValuePair<string, IJsonConfig>> legacy = applicationContext.UserSettingsStore?.List ?? Enumerable.Empty<KeyValuePair<string, IJsonConfig>>();
        foreach (var (key, config) in legacy)
        {
            try
            {
                // The runtime type, not IJsonConfig: the interface carries no settings members.
                var node = JsonSerializer.SerializeToNode(config, config.GetType(), options);
                if (node is JsonObject settings)
                {
                    var schemaKey = settings.Select(static pair => pair.Key).FirstOrDefault(static name => StringComparer.OrdinalIgnoreCase.Equals(name, SchemaPropertyName));
                    if (schemaKey is not null)
                    {
                        settings.Remove(schemaKey);
                    }
                }

                list[key] = node;
            }
            catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException or TargetInvocationException)
            {
                if (logger is not null)
                {
                    LogSkippedEntry(logger, key, exception);
                }
            }
        }

        foreach (var settingsType in (componentConfigs ?? []).Where(static c => c.UserEditable).Select(static c => c.SettingsType).Distinct())
        {
            var key = settingsType.FullName ?? settingsType.Name;
            try
            {
                var monitorType = typeof(IOptionsMonitor<>).MakeGenericType(settingsType);
                var current = services.GetService(monitorType) is { } monitor
                    ? monitorType.GetProperty(nameof(IOptionsMonitor<object>.CurrentValue))?.GetValue(monitor)
                    : null;
                if (current is not null)
                {
                    list[key] = JsonSerializer.SerializeToNode(current, settingsType, options);
                }
            }
            catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException or TargetInvocationException)
            {
                if (logger is not null)
                {
                    LogSkippedEntry(logger, key, exception);
                }
            }
        }

        return new SettingsSnapshot(list);
    }
}
