// -------------------------------------------------------------------------------
// <copyright file="SettingsHub.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.SignalR.Hubs
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Microsoft.AspNetCore.SignalR;
    using Microsoft.Extensions.Logging;
    using Xpleria.App;

    /// <summary>
    /// The SignalR hub that is used by the frontend to
    /// fetch or update the settings.
    /// </summary>
    public class SettingsHub : Hub
    {
        private readonly IApplicationContext applicationContext;
        private readonly ILogger logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsHub"/> class.
        /// </summary>
        /// <param name="applicationContext">The application context object.</param>
        /// <param name="logger">The logging service.</param>
        public SettingsHub(IApplicationContext applicationContext, ILogger<SettingsHub> logger)
        {
            this.applicationContext = applicationContext;
            this.logger = logger;
        }

        /// <inheritdoc/>
        public override Task OnConnectedAsync()
        {
            this.Clients.Caller.SendAsync("SettingsUpdated", this.applicationContext.UserSettingsContainer);
            return base.OnConnectedAsync();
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
            if (this.applicationContext.UserSettingsContainer?.List.ContainsKey(userSettingsFullyQualifiedName) == true)
            {
                this.applicationContext.UserSettingsContainer.List[userSettingsFullyQualifiedName].UpdateConfig(settingsString);
                this.logger.LogInformation("Settings Updated");
            }
            else
            {
                this.logger.LogError("Settings key not found: {userSettingsFullyQualifiedName}", userSettingsFullyQualifiedName);
            }
        }
    }
}
