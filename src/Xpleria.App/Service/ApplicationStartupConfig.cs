// -------------------------------------------------------------------------------
// <copyright file="ApplicationStartupConfig.cs" company="Xpleria.com">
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
    public class ApplicationStartupConfig : IApplicationStartupConfig
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ApplicationStartupConfig"/> class.
        /// </summary>
        /// <param name="hostingEnvironment">The hosting environment type.</param>
        /// <param name="serviceInfo">The service information.</param>
        /// <param name="cancellationToken">The cancellation token of the application.</param>
        public ApplicationStartupConfig(HostingEnvironmentType hostingEnvironment, IServiceInfo serviceInfo, CancellationToken cancellationToken)
        {
            this.CancellationToken = cancellationToken;
            this.HostingEnvironment = hostingEnvironment;
            this.ServiceInfo = serviceInfo;
        }

        /// <summary>
        /// Gets the cancellation token of the application.
        /// </summary>
        public CancellationToken CancellationToken { get; }

        /// <summary>
        /// Gets the type of the hosting environment.
        /// </summary>
        public HostingEnvironmentType HostingEnvironment { get; }

        /// <summary>
        /// Gets or sets the service information.
        /// </summary>
        public IServiceInfo ServiceInfo { get; set; }
    }
}
