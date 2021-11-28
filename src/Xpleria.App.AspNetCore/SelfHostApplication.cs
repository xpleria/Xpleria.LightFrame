// -------------------------------------------------------------------------------
// <copyright file="SelfHostApplication.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using Lamar;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.Extensions.FileProviders;
    using Microsoft.Extensions.Logging;
    using Xpleria.App.Extensions;
    using Xpleria.App.AspNetCore.Hosting;
    using Xpleria.App.Service;
    using Xpleria.App.AspNetCore.Settings;
    using Xpleria.App.AspNetCore.Extensions;

    /// <summary>
    /// The base class for a web application.
    /// </summary>
    public class SelfHostApplication : AspNetCoreApplication, ISelfHostApplication
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SelfHostApplication"/> class
        /// and loads all the modules.
        /// </summary>
        /// <param name="container">The application-wide IoC container.</param>
        /// <param name="applicationStartupConfig">The startup configuration of the application.</param>
        /// <param name="logger">The loggin service.</param>
        public SelfHostApplication(IContainer container, IApplicationStartupConfig applicationStartupConfig, ILogger<SelfHostApplication> logger)
            : base(container, applicationStartupConfig, logger)
        {
            this.SelfHostSettings = new SelfHostSettings(new Uri("http://127.0.0.1:7230"));
            this.ConfigureSettings(this.SelfHostSettings);
        }

        /// <inheritdoc/>
        public virtual IAspNetCoreSettings? AspNetCoreSettings { get; protected set; }

        /// <inheritdoc/>
        public virtual ISelfHostSettings? SelfHostSettings { get; protected set; }

        /// <inheritdoc/>
        public void ConfigureApp(IApplicationBuilder app)
        {
            if (this.AspNetCoreSettings == null)
            {
                throw new InvalidOperationException("Cannot configure app if ASP NET Core settings object is null");
            }

            if (this.SelfHostSettings == null)
            {
                throw new InvalidOperationException("Cannot configure app if Self Host settings object is null");
            }

            this.Logger.LogTrace(" ==== Configuring Web Host ==== ");

            this.Logger.LogTrace($" -- Adding application web files.\n{this.GetType().Assembly.FullName}\n{this.AspNetCoreSettings.WebRootNamespace}");

            app.UseStaticFiles(new StaticFileOptions()
            {
                FileProvider = new EmbeddedFileProvider(this.GetType().Assembly, this.AspNetCoreSettings.WebRootNamespace),
                RequestPath = this.AspNetCoreSettings.GetBaseHref(),
            });

            app.UseRouting();

            app.UseEndpoints(endpoints =>
            {
                foreach (var signalRMapping in this.AspNetCoreSettings.GetSignalRMappings())
                {
                    signalRMapping.Map(endpoints);
                }

                foreach (var mvcRouteMapping in this.AspNetCoreSettings.GetMvcRouteMappings())
                {
                    mvcRouteMapping.Map(endpoints);
                }

                endpoints.MapFallback(async context => await context.ReturnIndexFile(this.GetType().Assembly, this.AspNetCoreSettings.WebRootNamespace).ConfigureAwait(false));

                if (this.SelfHostSettings.Url != null && this.SelfHostSettings.EnableFrameworkHubs)
                {
                    endpoints.AddFrameworkHubs(this.AspNetCoreSettings.GetBaseHref());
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
}
