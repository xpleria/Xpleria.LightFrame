// -------------------------------------------------------------------------------
// <copyright file="SelfHostSettings.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Settings
{
    using System;
    using Xpleria.App.AspNetCore.SignalR.Hubs;

    /// <summary>
    /// The base class for web settings.
    /// </summary>
    public class SelfHostSettings : ISelfHostSettings
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SelfHostSettings"/> class.
        /// </summary>
        /// <param name="url">The URL for a self host server.</param>
        public SelfHostSettings(Uri url)
        {
            this.Url = url;
        }

        /// <inheritdoc/>
        public string BrowserTitle { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether the default hubs are to be enabled.
        /// Enables the <see cref="LogHub"/>, <see cref="NotificationHub"/> and the <see cref="SettingsHub"/>.
        /// The path at which the hub will be registered is in the following format: <code>/[base-href]/framework/[hub-name]-hub</code>
        /// </summary>
        public bool EnableFrameworkHubs { get; set; } = true;

        /// <inheritdoc/>
        public bool LaunchBrowser { get; set; }

        /// <inheritdoc/>
        public virtual Uri Url { get; set; }
    }
}
