// -------------------------------------------------------------------------------
// <copyright file="AspNetCorePlugin.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.AspNetCore.App
{
    using Lamar;
    using Microsoft.Extensions.Logging;
    using Xpleria.App;
    using Xpleria.App.AspNetCore.Settings;
    using Xpleria.App.Extensions;

    /// <summary>
    /// The abstract class for a plugin.
    /// </summary>
    public abstract class AspNetCorePlugin : ConsolePlugin, IAspNetCorePlugin
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ConsolePlugin"/> class.
        /// </summary>
        /// <param name="pluginName">The name of the plugin.</param>
        /// <param name="applicationContainer">The IoC container of the application.</param>
        /// <param name="logger">The logging service.</param>
        public AspNetCorePlugin(string pluginName, IContainer applicationContainer, ILogger<AspNetCorePlugin> logger)
            : base(pluginName, applicationContainer, logger)
        {
            if (string.IsNullOrEmpty(pluginName))
            {
                throw new System.ArgumentException("Plugin name cannot be null or empty.", nameof(pluginName));
            }

            this.AspNetCoreSettings = new PluginAspNetCoreSettings
            {
                WebPath = pluginName.ToUrlFriendly(),
                WebRootNamespace = this.GetType().Namespace + ".WebRoot",
            };
        }

        /// <inheritdoc/>
        public IPluginAspNetCoreSettings AspNetCoreSettings { get; }
    }
}
