// -------------------------------------------------------------------------------
// <copyright file="IAspNetCorePlugin.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using Xpleria.App.AspNetCore.Settings;

    /// <summary>
    /// The interface for an Application Module.
    /// </summary>
    public interface IAspNetCorePlugin : IPlugin
    {
        /// <summary>
        /// Gets the ASP Net Core settings of the component.
        /// </summary>
        IPluginAspNetCoreSettings AspNetCoreSettings { get; }
    }
}
