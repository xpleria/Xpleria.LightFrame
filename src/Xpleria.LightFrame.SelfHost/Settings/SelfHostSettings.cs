// -------------------------------------------------------------------------------
// <copyright file="SelfHostSettings.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost.Settings;

using System;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.Web.SignalR.Hubs;

/// <summary>
/// The base class for web settings.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="SelfHostSettings"/> class.
/// </remarks>
/// <param name="url">The URL for a self host server.</param>
public class SelfHostSettings(Uri url) : ISelfHostSettings
{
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
    public virtual Uri Url { get; set; } = url;
}