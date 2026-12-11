// -------------------------------------------------------------------------------
// <copyright file="SelfHostApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost;

using Microsoft.AspNetCore.Builder;
using WebApp = Microsoft.AspNetCore.Builder.WebApplication;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.SelfHost.Settings;
using Xpleria.LightFrame.Web;
using Xpleria.LightFrame.Web.Extensions;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.Service;

/// <summary>
/// The base class for a web application.
/// </summary>
public class SelfHostApplication : Web.WebApplication, ISelfHostApplication
{
    private bool settingsConfigured;

    /// <summary>
    /// Initializes a new instance of the <see cref="SelfHostApplication"/> class
    /// and loads all the modules.
    /// </summary>
    /// <param name="applicationStartupConfig">The startup configuration of the application.</param>
    /// <param name="logger">The logging service.</param>
    public SelfHostApplication(IApplicationStartupConfig applicationStartupConfig, ILogger<SelfHostApplication> logger)
        : base(applicationStartupConfig, logger)
    {
    }

    /// <inheritdoc/>
    public virtual IWebSettings? WebSettings { get; protected set; }

#pragma warning disable S1075 // Intentional loopback default; ConfigureSettings can override it.
    /// <inheritdoc/>
    public virtual ISelfHostSettings? SelfHostSettings { get; protected set; } = new SelfHostSettings(new Uri("http://127.0.0.1:7230"));
#pragma warning restore S1075

    /// <inheritdoc/>
    public void ConfigureApp(WebApp app)
    {
        if (!this.settingsConfigured && this.SelfHostSettings is { } selfHostSettings)
        {
            this.ConfigureSettings(selfHostSettings);
            this.settingsConfigured = true;
        }

        if (this.WebSettings == null)
        {
            throw new InvalidOperationException("Cannot configure app if ASP NET Core settings object is null");
        }

        if (this.SelfHostSettings == null)
        {
            throw new InvalidOperationException("Cannot configure app if Self Host settings object is null");
        }

        this.Logger.LogTrace(" ==== Configuring Web Host ==== ");

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Adding application web files.\n{Assembly}\n{WebRootNamespace}", this.GetType().Assembly.FullName, this.WebSettings.WebRootNamespace);
        }

        app.UseStaticFiles(new StaticFileOptions()
        {
            FileProvider = new EmbeddedFileProvider(this.GetType().Assembly, this.WebSettings.WebRootNamespace),
            RequestPath = this.WebSettings.GetBaseHref(),
        });

        app.UseRouting();

        foreach (var signalRMapping in this.WebSettings.GetSignalRMappings())
        {
            signalRMapping.Map(app);
        }

        foreach (var mvcRouteMapping in this.WebSettings.GetMvcRouteMappings())
        {
            mvcRouteMapping.Map(app);
        }

        app.MapFallback(async context => await context.ReturnIndexFile(this.GetType().Assembly, this.WebSettings.WebRootNamespace).ConfigureAwait(false));

        if (this.SelfHostSettings.Url != null && this.SelfHostSettings.EnableFrameworkHubs)
        {
            app.AddFrameworkHubs(this.WebSettings.GetBaseHref());
            if (this.SelfHostSettings.LaunchBrowser)
            {
                Browser.Launch(this.SelfHostSettings.Url, this.CancellationToken, this.SelfHostSettings.BrowserTitle);
            }
        }

        this.Configure(app);
    }

    /// <summary>
    /// Override this method to configure the ASP .Net Core app. Only for modules using Web Host.
    /// </summary>
    /// <param name="app">The application builder object that is used to configure the application's request pipeline.</param>
    protected virtual void Configure(IApplicationBuilder app)
    {
    }

    /// <summary>
    /// Override this method to configure the self-host settings of the module.
    /// </summary>
    /// <remarks>
    /// Invoked once at the start of <see cref="ConfigureApp(WebApp)"/> after derived construction
    /// completes and before the request pipeline is configured.
    /// </remarks>
    /// <param name="selfHostSettings">The settings of a self-host component.</param>
    protected virtual void ConfigureSettings(ISelfHostSettings selfHostSettings)
    {
    }
}