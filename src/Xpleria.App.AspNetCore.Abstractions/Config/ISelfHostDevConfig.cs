// -------------------------------------------------------------------------------
// <copyright file="ISelfHostDevConfig.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Config
{
    using Xpleria.App.Config;

    /// <summary>
    /// The interface for an application dev config.
    /// </summary>
    public interface ISelfHostDevConfig : IJsonConfig
    {
        /// <summary>
        /// Gets or sets the IP Address to be used for the ASP .Net Core host.
        /// </summary>
        string IpAddress { get; set; }

        /// <summary>
        /// Gets or sets the Port number to be used for the ASP .Net Core host.
        /// </summary>
        int Port { get; set; }
    }
}