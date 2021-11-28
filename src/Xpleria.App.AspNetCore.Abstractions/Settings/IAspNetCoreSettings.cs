// -------------------------------------------------------------------------------
// <copyright file="IAspNetCoreSettings.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using Microsoft.AspNetCore.Http.Connections;
    using Microsoft.AspNetCore.SignalR;
    using Xpleria.App.AspNetCore.Mvc;
    using Xpleria.App.AspNetCore.SignalR;
    using Xpleria.App.AspNetCore.Cors;

    /// <summary>
    /// The interface for application web settings.
    /// </summary>
    public interface IAspNetCoreSettings
    {
        /// <summary>
        /// Gets or sets a value indicating whether the SPA index file is to be configured.
        /// </summary>
        bool ConfigureSpaIndex { get; set; }

        /// <summary>
        /// Gets or sets the CORS policy.
        /// </summary>
        ICorsPolicy? CorsPolicy { get; set; }

        /// <summary>
        /// Gets or sets the web path. This will be used to generate the base HREF.
        /// </summary>
        string WebPath { get; set; }

        /// <summary>
        /// Gets or sets the assembly of the Web Root of the component.
        /// </summary>
        Assembly WebRootAssembly { get; set; }

        /// <summary>
        /// Gets or sets the namespace of the Web Root of the component.
        /// </summary>
        string WebRootNamespace { get; set; }

        /// <summary>
        /// Adds a SignalR mapping.
        /// </summary>
        /// <typeparam name="THub">The <see cref="Hub"/> class type.</typeparam>
        /// <param name="relativePath">The path to which the hub will be mapped.
        /// The result of <see cref="GetBaseHref"/> is automatically prepended.</param>
        void AddSignalRMapping<THub>(string relativePath)
            where THub : Hub;

        /// <summary>
        /// Adds a SignalR mapping.
        /// </summary>
        /// <typeparam name="THub">The <see cref="Hub"/> class type.</typeparam>
        /// <param name="relativePath">The path to which the hub will be mapped.
        /// The result of <see cref="GetBaseHref"/> is automatically prepended.</param>
        /// <param name="configureOptions">The options to configure the SignalR mapping.</param>
        void AddSignalRMapping<THub>(string relativePath, Action<HttpConnectionDispatcherOptions> configureOptions)
            where THub : Hub;

        /// <summary>
        /// Adds an MVC route mapping.
        /// </summary>
        /// <param name="routeName">The name of the route.</param>
        /// <param name="controller">The name of the controller for the route.</param>
        /// <param name="action">The name of the action method.</param>
        /// <param name="routePattern">The URL pattern of the route.</param>
        void AddMvcRouteMapping(string routeName, string controller, string action, string routePattern);

        /// <summary>
        /// Clears the MVC route mappings of the component.
        /// </summary>
        void ClearMvcRouteMappings();

        /// <summary>
        /// Clears the SignalR mappings of the component.
        /// </summary>
        void ClearSignalRMappings();

        /// <summary>
        /// Gets the base path to be prepended to a URL.
        /// </summary>
        /// <returns>The base path to be prepended to a URL.</returns>
        string GetBaseHref();

        /// <summary>
        /// Gets the MVC route mappings of the component.
        /// </summary>
        /// <returns>Returns the list of MVC route mappings of the component.</returns>
        IList<IMvcRouteMapping> GetMvcRouteMappings();

        /// <summary>
        /// Gets the SignalR hub mappings of the component.
        /// </summary>
        /// <returns>Returns the list of SignalR hub mappings of the component.</returns>
        IList<ISignalRMapping> GetSignalRMappings();
    }
}
