// -------------------------------------------------------------------------------
// <copyright file="SelfHostApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.SelfHost.Extensions;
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
    /// <summary>
    /// Initializes a new instance of the <see cref="SelfHostApplication"/> class
    /// and loads all the modules.
    /// </summary>
    /// <param name="serviceProvider">The application-wide IoC container.</param>
    /// <param name="applicationStartupConfig">The startup configuration of the application.</param>
    /// <param name="logger">The loggin service.</param>
    public SelfHostApplication(IServiceProvider serviceProvider, IApplicationStartupConfig applicationStartupConfig, ILogger<SelfHostApplication> logger)
        : base(serviceProvider, applicationStartupConfig, logger)
    {
        this.SelfHostSettings = new SelfHostSettings(new Uri("http://127.0.0.1:7230"));
        this.ConfigureSettings(this.SelfHostSettings);
    }

    /// <inheritdoc/>
    public virtual IWebSettings? WebSettings { get; protected set; }

    /// <inheritdoc/>
    public virtual ISelfHostSettings? SelfHostSettings { get; protected set; }

    /// <inheritdoc/>
    public void ConfigureApp(IApplicationBuilder app)
    {
        if (this.WebSettings == null)
        {
            throw new InvalidOperationException("Cannot configure app if ASP NET Core settings object is null");
        }

        if (this.SelfHostSettings == null)
        {
            throw new InvalidOperationException("Cannot configure app if Self Host settings object is null");
        }

        this.Logger.LogTrace(" ==== Configuring Web Host ==== ");

        this.Logger.LogTrace(" -- Adding application web files.\n{assembly}\n{webRootNamespace}", this.GetType().Assembly.FullName, this.WebSettings.WebRootNamespace);

        app.UseStaticFiles(new StaticFileOptions()
        {
            FileProvider = new EmbeddedFileProvider(this.GetType().Assembly, this.WebSettings.WebRootNamespace),
            RequestPath = this.WebSettings.GetBaseHref(),
        });

        app.UseRouting();

        app.UseEndpoints(endpoints =>
        {
            foreach (var signalRMapping in this.WebSettings.GetSignalRMappings())
            {
                signalRMapping.Map(endpoints);
            }

            foreach (var mvcRouteMapping in this.WebSettings.GetMvcRouteMappings())
            {
                mvcRouteMapping.Map(endpoints);
            }

            endpoints.MapFallback(async context => await context.ReturnIndexFile(this.GetType().Assembly, this.WebSettings.WebRootNamespace).ConfigureAwait(false));

            if (this.SelfHostSettings.Url != null && this.SelfHostSettings.EnableFrameworkHubs)
            {
                endpoints.AddFrameworkHubs(this.WebSettings.GetBaseHref());
                if (this.SelfHostSettings.LaunchBrowser)
                {
                    Browser.Launch(this.SelfHostSettings.Url, this.CancellationToken, this.SelfHostSettings.BrowserTitle);
                }
            }
        });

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
    /// Override this method to configure the ASP .Net Core settings of the module.
    /// </summary>
    /// <param name="selfHostpNetCoreSettings">The ASP .Net Core settings of a self-host component.</param>
    protected virtual void ConfigureSettings(ISelfHostSettings selfHostpNetCoreSettings)
    {
    }
}