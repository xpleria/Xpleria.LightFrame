// -------------------------------------------------------------------------------
// <copyright file="IApplicationStartupConfig.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Service
{
    using System.Threading;
    using Xpleria.App.Enums;

    /// <summary>
    /// An interface for the startup configuration of the application.
    /// </summary>
    public interface IApplicationStartupConfig
    {
        /// <summary>
        /// Gets the cancellation token of the application.
        /// </summary>
        CancellationToken CancellationToken { get; }

        /// <summary>
        /// Gets the type of the hosting environment.
        /// </summary>
        HostingEnvironmentType HostingEnvironment { get; }

        /// <summary>
        /// Gets or sets the service information.
        /// </summary>
        IServiceInfo ServiceInfo { get; set; }
    }
}
