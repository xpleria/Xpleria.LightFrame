// -------------------------------------------------------------------------------
// <copyright file="ICloudModule.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Cloud
{
    using Xpleria.App.AspNetCore;

    /// <summary>
    /// The interface for an Application Module.
    /// </summary>
    public interface ICloudModule : IAspNetCoreModule
    {
        /// <summary>
        /// Block the calling thread until shutdown is triggered via Ctrl+C or SIGTERM.
        /// </summary>
        void WaitForShutdown();
    }
}
