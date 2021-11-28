// -------------------------------------------------------------------------------
// <copyright file="IAspNetCoreModule.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using Xpleria.App.AspNetCore.Settings;

    /// <summary>
    /// The interface for an Application Module.
    /// </summary>
    public interface IAspNetCoreModule : IModule
    {
        /// <summary>
        /// Gets the ASP Net Core settings of the component.
        /// </summary>
        IAspNetCoreSettings AspNetCoreSettings { get; }
    }
}
