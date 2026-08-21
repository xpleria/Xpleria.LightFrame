// -------------------------------------------------------------------------------
// <copyright file="IWebPlugin.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using Xpleria.LightFrame.Web.Settings;

/// <summary>
/// The interface for a Web Plugin.
/// </summary>
public interface IWebPlugin : IPlugin
{
    /// <summary>
    /// Gets the ASP Net Core settings of the component.
    /// </summary>
    IPluginWebSettings WebSettings { get; }
}