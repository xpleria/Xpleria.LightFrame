// -------------------------------------------------------------------------------
// <copyright file="SelfHostModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SeflHost;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Web;
using Xpleria.LightFrame.Web.Extensions;
using Xpleria.LightFrame.SeflHost.Hosting;
using Xpleria.LightFrame.SeflHost.Settings;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.Web.SignalR.Hubs;

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
public abstract class SelfHostModule<TPlugin> : WebModule<TPlugin>, ISelfHostModule
    where TPlugin : IPlugin
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SelfHostModule{TPluginType}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    public SelfHostModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<SelfHostModule<TPlugin>> logger)
        : base(moduleName, applicationServiceProvider, logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SelfHostModule{TPluginType}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    public SelfHostModule(string moduleName, string moduleWebPath, IServiceProvider applicationServiceProvider, ILogger<SelfHostModule<TPlugin>> logger)
        : base(moduleName, moduleWebPath, applicationServiceProvider, logger)
    {
    }

    /// <inheritdoc/>
    public ISelfHostSettings SelfHostSettings { get; set; } = new SelfHostSettings(new Uri("http://localhost:8400"));

    /// <summary>
    /// Gets the web host object.
    /// </summary>
    protected IHost? Host { get; private set; }

    /// <inheritdoc/>
    public sealed override void Init()
    {
        base.Init();

        this.ConfigureSelfHostSettings(this.SelfHostSettings);

        this.LoadAllPlugins();

        if (this.SelfHostSettings.Url == null)
        {
            this.Logger.LogError("URL is null in SelfHostSettings for {module}.", this.Name);
            return;
        }

        this.Logger.LogTrace(" -- Starting Web Host for Module: {module} at {url}", this.Name, this.SelfHostSettings.Url);

        this.Host = SelfHost.RunAsync(this.SelfHostSettings.Url, this.ApplicationContext, this.ConfigureServicesInternal, this.ConfigureApp, this.ConfigureKestrel, this.ConfigureHost);
        if (this.SelfHostSettings.LaunchBrowser)
        {
            var uriBuilder = new UriBuilder(this.SelfHostSettings.Url);
            if (this.SelfHostSettings.Url.Host == "any")
            {
                uriBuilder.Host = "localhost";
            }

            Browser.Launch(uriBuilder.Uri, this.ApplicationContext.CancellationToken, this.SelfHostSettings.BrowserTitle);
        }

        this.SetPluginContainers();

        this.OnInit();

        this.InitPlugins();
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

    private void ApplicationContext_UserSettingsStoreUpdated(object? sender, ConfigStoreUpdatedEventArgs e)
    {
        this.ServiceProvider?.GetService<IHubContext<SettingsHub>>()?.Clients.All.SendAsync("SettingsUpdated", this.ApplicationContext.UserSettingsStore);
    }

    private void ConfigureApp(IApplicationBuilder app)
    {
        this.ConfigureAppInternal(app);
        app.UseEndpoints(endpoints =>
        {
                if (this.SelfHostSettings.Url != null && this.SelfHostSettings.EnableFrameworkHubs)
                {
                    endpoints.AddFrameworkHubs(this.WebSettings.GetBaseHref());
                    this.ApplicationContext.UserSettingsStoreUpdated += this.ApplicationContext_UserSettingsStoreUpdated;
                }
        });
    }
}