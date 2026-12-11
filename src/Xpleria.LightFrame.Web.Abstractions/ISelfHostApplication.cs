// -------------------------------------------------------------------------------
// <copyright file="ISelfHostApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using Microsoft.AspNetCore.Builder;
using WebApp = Microsoft.AspNetCore.Builder.WebApplication;
using Xpleria.LightFrame.Web.Settings;

/// <summary>
/// An interface that defines an Application object.
/// </summary>
public interface ISelfHostApplication : IApplication
{
    /// <summary>
    /// Gets the ASP Net Core settings of the component.
    /// </summary>
    IWebSettings? WebSettings { get; }

    /// <summary>
    /// Gets the self-host settings of the component.
    /// </summary>
    ISelfHostSettings? SelfHostSettings { get; }

    /// <summary>
    /// Configures the ASP.NET Core Web Host. The built <see cref="WebApplication"/> — the
    /// pipeline-moment handoff (host owns the server; modules declare).
    /// </summary>
    /// <param name="app">The web application built by the host, after the load moment completes.</param>
    void ConfigureApp(WebApp app);
}