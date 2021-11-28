// -------------------------------------------------------------------------------
// <copyright file="SelfHostModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using System;
    using Lamar;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.AspNetCore.Server.Kestrel.Core;
    using Microsoft.AspNetCore.SignalR;
    using Microsoft.Extensions.Logging;
    using Xpleria.App.Config;
    using Xpleria.App.AspNetCore.Settings;
    using Xpleria.App.Extensions;
    using Xpleria.App.AspNetCore.Hosting;
    using Xpleria.App.AspNetCore.SignalR.Hubs;
    using Xpleria.App.AspNetCore.Extensions;

    /// <summary>
    /// The abstract class for an application module.
    /// </summary>
    /// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
    public abstract class SelfHostModule<TPlugin> : BaseAspNetCoreModule<TPlugin>, ISelfHostModule
        where TPlugin : IPlugin
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SelfHostModule{TPluginType}"/> class.
        /// </summary>
        /// <param name="moduleName">The name of the module.</param>
        /// <param name="logger">The logging service.</param>
        /// <param name="applicationContainer">The application's IoC Container.</param>
        public SelfHostModule(string moduleName, IContainer applicationContainer, ILogger<SelfHostModule<TPlugin>> logger)
            : base(moduleName, applicationContainer, logger)
        {
            this.ConfigureSelfHostSettings(this.SelfHostSettings);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="SelfHostModule{TPluginType}"/> class.
        /// </summary>
        /// <param name="moduleName">The name of the module.</param>
        /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
        /// <param name="logger">The logging service.</param>
        /// <param name="applicationContainer">The application's IoC Container.</param>
        public SelfHostModule(string moduleName, string moduleWebPath, IContainer applicationContainer, ILogger<SelfHostModule<TPlugin>> logger)
            : base(moduleName, moduleWebPath, applicationContainer, logger)
        {
            this.ConfigureSelfHostSettings(this.SelfHostSettings);
        }

        /// <inheritdoc/>
        public ISelfHostSettings SelfHostSettings { get; set; } = new SelfHostSettings(new Uri("http://localhost:8400"));

        /// <summary>
        /// Gets the web host object.
        /// </summary>
        protected IWebHost? Host { get; private set; }

        /// <inheritdoc/>
        public override void Init()
        {
            this.LoadAllPlugins();

            // var host =
            if (this.SelfHostSettings.Url == null)
            {
                this.Logger.LogError($"URL is null in AspNetCoreSettings for {this.Name}.");
                return;
            }

            this.Logger.LogTrace($" -- Starting Web Host for Module: {this.Name} at {this.SelfHostSettings.Url}");

            this.Host = SelfHost.RunAsync(this.SelfHostSettings.Url, this.ApplicationContext, this.ConfigureServices, this.ConfigureApp, this.ConfigureKestrel, this.ConfigureHost);
            if (this.SelfHostSettings.LaunchBrowser)
            {
                var uriBuilder = new UriBuilder(this.SelfHostSettings.Url);
                if (this.SelfHostSettings.Url.Host == "any")
                {
                    uriBuilder.Host = "localhost";
                }

                Browser.Launch(uriBuilder.Uri, this.ApplicationContext.CancellationToken, this.SelfHostSettings.BrowserTitle);
            }

            this.InitPlugins();

            this.OnInit();
        }

        /// <summary>
        /// Override this method to configure the ASP .Net Core web host.
        /// </summary>
        /// <param name="webHostBuilder">The builder object for the web host.</param>
        protected virtual void ConfigureHost(IWebHostBuilder webHostBuilder)
        {
        }

        /// <summary>
        /// Override this method to set custom kestrel server options.
        /// </summary>
        /// <param name="kestrelServerOptions">The options for kestrel server.</param>
        protected virtual void ConfigureKestrel(KestrelServerOptions kestrelServerOptions)
        {
        }

        /// <summary>
        /// Override this method to set custom self host settings.
        /// </summary>
        /// <param name="selfHostSettings">The self host settings.</param>
        protected virtual void ConfigureSelfHostSettings(ISelfHostSettings selfHostSettings)
        {
        }

        private void ApplicationContext_UserSettingsContainerUpdated(object? sender, ConfigContainterUpdatedEventArgs e)
        {
            this.Container?.GetInstance<IHubContext<SettingsHub>>()?.Clients.All.SendAsync("SettingsUpdated", this.ApplicationContext.UserSettingsContainer);
        }

        private void ConfigureApp(IApplicationBuilder app)
        {
            this.ConfigureAppInternal(app);
            app.UseEndpoints(endpoints =>
            {
                if (this.SelfHostSettings.Url != null && this.SelfHostSettings.EnableFrameworkHubs)
                {
                    endpoints.AddFrameworkHubs(this.AspNetCoreSettings.GetBaseHref());
                    this.ApplicationContext.UserSettingsContainerUpdated += this.ApplicationContext_UserSettingsContainerUpdated;
                }
            });
        }

        private void ConfigureServices(ServiceRegistry services)
        {
            this.ConfigureServicesInternal(services);
        }
    }
}
