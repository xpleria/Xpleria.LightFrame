// -------------------------------------------------------------------------------
// <copyright file="SettingsHub.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.SignalR.Hubs;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Configuration;
using System.Text.Json.Nodes;

/// <summary>
/// The SignalR hub that is used by the frontend to
/// fetch or update the settings.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="SettingsHub"/> class.
/// </remarks>
/// <param name="applicationContext">The application context object.</param>
/// <param name="logger">The logging service.</param>
/// <param name="configLifecycle">The component-config lifecycle manager (the Level 3 write path),
/// when the new configuration system is composed; <see langword="null"/> for store-only consumers.</param>
/// <param name="componentConfigs">The registered component configs, when the new configuration
/// system is composed; <see langword="null"/> for store-only consumers.</param>
public class SettingsHub(IApplicationContext applicationContext, ILogger<SettingsHub> logger, ConfigLifecycleManager? configLifecycle = null, IEnumerable<IComponentConfig>? componentConfigs = null) : Hub
{
    private readonly IApplicationContext applicationContext = applicationContext;
    private readonly ILogger logger = logger;
    private readonly ConfigLifecycleManager? configLifecycle = configLifecycle;
    private readonly IEnumerable<IComponentConfig>? componentConfigs = componentConfigs?.Any() == true
        ? componentConfigs
        : applicationContext.ServiceProvider?.GetServices<IComponentConfig>();

    /// <summary>
    /// Sends the caller a <see cref="SettingsSnapshot"/> of the current user-editable settings
    /// (<c>SettingsUpdated</c>). It contains values, not only the legacy store's metadata, and it is
    /// sent even when no legacy store is in use.
    /// </summary>
    /// <returns>A task that completes once the snapshot has been sent.</returns>
    public async override Task OnConnectedAsync()
    {
        var snapshot = SettingsSnapshot.Create(this.applicationContext, this.componentConfigs);
        await this.Clients.Caller.SendAsync("SettingsUpdated", snapshot, this.applicationContext.CancellationToken).ConfigureAwait(false);
        await base.OnConnectedAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Gets legacy schemas and schemas for user-editable component configs.
    /// </summary>
    /// <returns>The schema text keyed by the settings type name used by the settings hub.</returns>
    public IDictionary<string, string> GetSchemaList()
    {
        var schemas = new Dictionary<string, string>(this.applicationContext.GetUserSettingsSchemaList(), StringComparer.Ordinal);
        if (this.componentConfigs is not null)
        {
            foreach (var schema in ComponentConfigSchemaCatalog.GetSchemaList(this.componentConfigs.Where(static componentConfig => componentConfig.UserEditable)))
            {
                schemas[schema.Key] = schema.Value;
            }
        }

        return schemas;
    }

    /// <summary>
    /// A method called by SignalR client hub when user updates the settings.
    /// </summary>
    /// <param name="userSettingsFullyQualifiedName">Fully qualified name of the component to which the settings belong.</param>
    /// <param name="settingsString">The JSON string of the settings object.</param>
    public void UpdateSettings(string userSettingsFullyQualifiedName, string settingsString)
    {
        // The NEW system first: the key matches a component config's settings type, the write
        // goes through the Level 3 write path (merge semantics - objects recursive, arrays
        // replace whole, null no-op - validated against the settings type, atomic file write,
        // per-path lock). The legacy store path stays for store-based consumers.
        var config = this.componentConfigs?.FirstOrDefault(c =>
            string.Equals(c.SettingsType.FullName, userSettingsFullyQualifiedName, StringComparison.OrdinalIgnoreCase));
        if (config is not null && this.configLifecycle is not null)
        {
            var result = this.configLifecycle.UpdateSection(config, settingsString);
            if (result.Success)
            {
                this.logger.LogInformation("Settings Updated");
            }
            else
            {
                this.logger.LogError("Settings update failed for '{UserSettingsFullyQualifiedName}': {Error}", userSettingsFullyQualifiedName, result.Error);
            }

            return;
        }

        if (this.applicationContext.UserSettingsStore?.List.ContainsKey(userSettingsFullyQualifiedName) == true)
        {
            this.applicationContext.UserSettingsStore.List[userSettingsFullyQualifiedName].UpdateConfig(settingsString);
            this.logger.LogInformation("Settings Updated");
            return;
        }

        this.logger.LogError("Settings key not found: {UserSettingsFullyQualifiedName}", userSettingsFullyQualifiedName);
    }
}