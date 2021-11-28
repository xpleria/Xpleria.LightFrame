// -------------------------------------------------------------------------------
// <copyright file="ISelfHostModule.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using Xpleria.App.AspNetCore.Settings;

    /// <summary>
    /// The interface for an Application Module.
    /// </summary>
    public interface ISelfHostModule : IAspNetCoreModule
    {
        /// <summary>
        /// Gets or sets the self host settings.
        /// </summary>
        ISelfHostSettings SelfHostSettings { get; set; }
    }
}
