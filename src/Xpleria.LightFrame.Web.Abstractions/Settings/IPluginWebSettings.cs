// -------------------------------------------------------------------------------
// <copyright file="IPluginWebSettings.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.Settings;

/// <summary>
/// The interface for application web settings.
/// </summary>
public interface IPluginWebSettings : IWebSettings
{
    /// <summary>
    /// Gets or sets the web path of the module. The base HREF of the plugin will then be
    /// /module-web-path/plugins/plugin-web-path.
    /// </summary>
    string ModuleWebPath { get; set; }
}