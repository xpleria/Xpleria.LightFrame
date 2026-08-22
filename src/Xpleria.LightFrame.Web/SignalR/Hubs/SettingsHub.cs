// -------------------------------------------------------------------------------
// <copyright file="SettingsHub.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.SignalR.Hubs;

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame;

/// <summary>
/// The SignalR hub that is used by the frontend to
/// fetch or update the settings.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="SettingsHub"/> class.
/// </remarks>
/// <param name="applicationContext">The application context object.</param>
/// <param name="logger">The logging service.</param>
public class SettingsHub(IApplicationContext applicationContext, ILogger<SettingsHub> logger) : Hub
{
    private readonly IApplicationContext applicationContext = applicationContext;
    private readonly ILogger logger = logger;

    /// <inheritdoc/>
    public async override Task OnConnectedAsync()
    {
        await this.Clients.Caller.SendAsync("SettingsUpdated", this.applicationContext.UserSettingsStore);
        await base.OnConnectedAsync();
    }

    /// <summary>
    /// Gets the list of user config schemas.
    /// </summary>
    /// <returns>Returns the list of user config schemas.</returns>
    public IDictionary<string, string> GetSchemaList() => this.applicationContext.GetUserSettingsSchemaList();

    /// <summary>
    /// A method called by SignalR client hub when user updates the settings.
    /// </summary>
    /// <param name="userSettingsFullyQualifiedName">Fully qualified name of the component to which the settings belong.</param>
    /// <param name="settingsString">The JSON string of the settings object.</param>
    public void UpdateSettings(string userSettingsFullyQualifiedName, string settingsString)
    {
        if (this.applicationContext.UserSettingsStore?.List.ContainsKey(userSettingsFullyQualifiedName) == true)
        {
            this.applicationContext.UserSettingsStore.List[userSettingsFullyQualifiedName].UpdateConfig(settingsString);
            this.logger.LogInformation("Settings Updated");
        }
        else
        {
            this.logger.LogError("Settings key not found: {userSettingsFullyQualifiedName}", userSettingsFullyQualifiedName);
        }
    }
}