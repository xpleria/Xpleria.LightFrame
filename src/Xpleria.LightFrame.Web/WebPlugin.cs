// -------------------------------------------------------------------------------
// <copyright file="WebPlugin.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using Lamar;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Extensions;
using Xpleria.LightFrame.Web.Settings;

/// <summary>
/// The abstract class for a plugin.
/// </summary>
public abstract class WebPlugin : ConsolePlugin, IWebPlugin
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WebPlugin"/> class.
    /// </summary>
    /// <param name="pluginName">The name of the plugin.</param>
    /// <param name="applicationContainer">The IoC container of the application.</param>
    /// <param name="logger">The logging service.</param>
    public WebPlugin(string pluginName, IContainer applicationContainer, ILogger<WebPlugin> logger)
        : base(pluginName, applicationContainer, logger)
    {
        if (string.IsNullOrEmpty(pluginName))
        {
            throw new ArgumentException("Plugin name cannot be null or empty.", nameof(pluginName));
        }

        this.WebSettings = new PluginWebSettings
        {
            WebPath = pluginName.ToUrlFriendly(),
            WebRootNamespace = this.GetType().Namespace + ".WebRoot",
        };
    }

    /// <inheritdoc/>
    public IPluginWebSettings WebSettings { get; }
}