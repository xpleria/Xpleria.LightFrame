// -------------------------------------------------------------------------------
// <copyright file="ISelfHostSettings.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Settings
{
    using System;

    /// <summary>
    /// The interface for application web settings.
    /// </summary>
    public interface ISelfHostSettings
    {
        /// <summary>
        /// Gets or sets a the browser title. This value is used to determine whether the web page
        /// is already open.
        /// </summary>
        string BrowserTitle { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the default hubs are to be enabled.
        /// The path at which the hub will be registered is in the following format: <code>/[base-href]/framework/[hub-name]-hub</code>
        /// </summary>
        bool EnableFrameworkHubs { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the browser is to be automatically launched on startup.
        /// </summary>
        bool LaunchBrowser { get; set; }

        /// <summary>
        /// Gets or sets the Url for the ASP Net Core server. Set this value to use
        /// an ASP .Net Core Web Host. Leave null if not using.
        /// </summary>
        Uri Url { get; set; }
    }
}
