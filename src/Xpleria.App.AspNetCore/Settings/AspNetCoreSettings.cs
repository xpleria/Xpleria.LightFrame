// -------------------------------------------------------------------------------
// <copyright file="AspNetCoreSettings.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Microsoft.AspNetCore.Http.Connections;
    using Microsoft.AspNetCore.SignalR;
    using Xpleria.App.AspNetCore.Cors;
    using Xpleria.App.AspNetCore.Mvc;
    using Xpleria.App.AspNetCore.SignalR;
    using Xpleria.App.Extensions;

    /// <summary>
    /// The base class for web settings.
    /// </summary>
    public class AspNetCoreSettings : IAspNetCoreSettings
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AspNetCoreSettings"/> class.
        /// </summary>
        public AspNetCoreSettings()
        {
            this.WebRootAssembly = this.GetType().Assembly;
            this.WebRootNamespace = this.GetType().Namespace ?? string.Empty;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AspNetCoreSettings"/> class.
        /// </summary>
        /// <param name="webRootAssembly">The assembly of the web root component.</param>
        /// <param name="webRootNamespace">The namespace of the web root component.</param>
        public AspNetCoreSettings(Assembly webRootAssembly, string webRootNamespace)
        {
            this.WebRootAssembly = webRootAssembly;
            this.WebRootNamespace = webRootNamespace;
        }

        /// <inheritdoc/>
        public bool ConfigureSpaIndex { get; set; } = true;

        /// <inheritdoc/>
        public ICorsPolicy? CorsPolicy { get; set; }

        /// <inheritdoc/>
        public string WebPath { get; set; } = string.Empty;

        /// <inheritdoc/>
        public Assembly WebRootAssembly { get; set; }

        /// <summary>
        /// Gets or sets the namespace of the WebRoot folder of the component. The default value is
        /// the namespace of the component class appended by ".WebRoot".
        /// </summary>
        public virtual string WebRootNamespace { get; set; }

        /// <summary>
        /// Gets the list of MVC Route Mappings.
        /// </summary>
        protected IList<IMvcRouteMapping> MvcRouteMappingList { get; } = new List<IMvcRouteMapping>();

        /// <summary>
        /// Gets the list of SignalR Route Mappings.
        /// </summary>
        protected IList<ISignalRMapping> SignalRMappingsList { get; } = new List<ISignalRMapping>();

        /// <inheritdoc/>
        public void AddMvcRouteMapping(string routeName, string controller, string action, string routePattern)
        {
            this.MvcRouteMappingList.Add(new MvcRouteMapping(routeName, controller, action, routePattern.GetAbsolutePath(this.GetBaseHref())));
        }

        /// <inheritdoc/>
        public void AddSignalRMapping<THub>(string relativePath)
            where THub : Hub => this.SignalRMappingsList.Add(new SignalRMapping<THub>(relativePath.GetAbsolutePath(this.GetBaseHref())));

        /// <inheritdoc/>
        public void ClearMvcRouteMappings() => this.MvcRouteMappingList.Clear();

        /// <inheritdoc/>
        public void ClearSignalRMappings() => this.SignalRMappingsList.Clear();

        /// <inheritdoc/>
        public void AddSignalRMapping<THub>(string relativePath, Action<HttpConnectionDispatcherOptions> configureOptions)
            where THub : Hub => this.SignalRMappingsList.Add(new SignalRMapping<THub>(relativePath.GetAbsolutePath(this.GetBaseHref()), configureOptions));

        /// <inheritdoc/>
        public virtual string GetBaseHref() => this.WebPath;

        /// <inheritdoc/>
        public IList<IMvcRouteMapping> GetMvcRouteMappings() => this.MvcRouteMappingList.Select(m => m).ToList();

        /// <inheritdoc/>
        public IList<ISignalRMapping> GetSignalRMappings() => this.SignalRMappingsList.Select(s => s).ToList();
    }
}
