// -------------------------------------------------------------------------------
// <copyright file="PluginAspNetCoreSettings.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Settings
{
    /// <summary>
    /// The interface for application web settings.
    /// </summary>
    public class PluginAspNetCoreSettings : AspNetCoreSettings, IPluginAspNetCoreSettings
    {
        /// <summary>
        /// Gets or sets the web path of the module. The base HREF of the plugin will then be
        /// /module-web-path/plugins/plugin-web-path.
        /// </summary>
        public string ModuleWebPath { get; set; } = string.Empty;
    }
}
