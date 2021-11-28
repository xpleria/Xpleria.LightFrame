// -------------------------------------------------------------------------------
// <copyright file="ISelfHostApplication.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using Microsoft.AspNetCore.Builder;
    using Xpleria.App.AspNetCore.Settings;

    /// <summary>
    /// An interface that defines an Application object.
    /// </summary>
    public interface ISelfHostApplication : IApplication
    {
        /// <summary>
        /// Gets the ASP Net Core settings of the component.
        /// </summary>
        IAspNetCoreSettings? AspNetCoreSettings { get; }

        /// <summary>
        /// Gets the self-host settings of the component.
        /// </summary>
        ISelfHostSettings? SelfHostSettings { get; }

        /// <summary>
        /// Configures the ASP.NET Core Web Host.
        /// </summary>
        /// <param name="app">Configures the application.</param>
        void ConfigureApp(IApplicationBuilder app);
    }
}
