// -------------------------------------------------------------------------------
// <copyright file="WebSettings.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.Settings;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Xpleria.LightFrame.Extensions;
using Xpleria.LightFrame.Web.Cors;
using Xpleria.LightFrame.Web.Mvc;
using Xpleria.LightFrame.Web.SignalR;

/// <summary>
/// The base class for web settings.
/// </summary>
public class WebSettings : IWebSettings
{
    private string webRootNamespace = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="WebSettings"/> class.
    /// </summary>
    public WebSettings()
    {
        this.WebRootAssembly = this.GetType().Assembly;
        this.webRootNamespace = this.GetType().Namespace ?? string.Empty;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WebSettings"/> class.
    /// </summary>
    /// <param name="webRootAssembly">The assembly of the web root component.</param>
    /// <param name="webRootNamespace">The namespace of the web root component.</param>
    public WebSettings(Assembly webRootAssembly, string webRootNamespace)
    {
        this.WebRootAssembly = webRootAssembly;
        this.webRootNamespace = webRootNamespace;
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
#pragma warning disable S2292 // The backing field allows constructor initialization without virtual setter dispatch.
    public virtual string WebRootNamespace
    {
        get => this.webRootNamespace;
        set => this.webRootNamespace = value;
    }
#pragma warning restore S2292

    /// <summary>
    /// Gets the list of MVC Route Mappings.
    /// </summary>
    protected IList<IMvcRouteMapping> MvcRouteMappingList { get; } = [];

    /// <summary>
    /// Gets the list of SignalR Route Mappings.
    /// </summary>
    protected IList<ISignalRMapping> SignalRMappingsList { get; } = [];

    /// <inheritdoc/>
    public void AddMvcRouteMapping(string routeName, string controller, string action, string routePattern)
    {
        this.MvcRouteMappingList.Add(new MvcRouteMapping(routeName, controller, action, routePattern.GetAbsolutePath(this.GetBaseHref())));
    }

    /// <inheritdoc/>
    public void AddSignalRMapping<THub>(string relativePath)
        where THub : Hub => this.SignalRMappingsList.Add(new SignalRMapping<THub>(relativePath.GetAbsolutePath(this.GetBaseHref())));

    /// <inheritdoc/>
    public void AddSignalRMapping<THub>(string relativePath, Action<HttpConnectionDispatcherOptions> configureOptions)
        where THub : Hub => this.SignalRMappingsList.Add(new SignalRMapping<THub>(relativePath.GetAbsolutePath(this.GetBaseHref()), configureOptions));

    /// <inheritdoc/>
    public void ClearMvcRouteMappings() => this.MvcRouteMappingList.Clear();

    /// <inheritdoc/>
    public void ClearSignalRMappings() => this.SignalRMappingsList.Clear();


    /// <inheritdoc/>
    public virtual string GetBaseHref() => this.WebPath;

    /// <inheritdoc/>
    public IList<IMvcRouteMapping> GetMvcRouteMappings() => [.. this.MvcRouteMappingList.Select(m => m)];

    /// <inheritdoc/>
    public IList<ISignalRMapping> GetSignalRMappings() => [.. this.SignalRMappingsList.Select(s => s)];
}