// -------------------------------------------------------------------------------
// <copyright file="SelfHostModule`2.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using WebApp = Microsoft.AspNetCore.Builder.WebApplication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Web;
using Xpleria.LightFrame.Web.Extensions;
using Xpleria.LightFrame.SelfHost.Hosting;
using Xpleria.LightFrame.SelfHost.Settings;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Web.SignalR;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.Web.SignalR.Hubs;

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TComponent">The interface to be implemented by the module's components.</typeparam>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
public abstract class SelfHostModule<TComponent, TPlugin> : WebModule<TComponent, TPlugin>, ISelfHostModule
    where TComponent : class, IComponent
    where TPlugin : IPlugin
{
    private readonly TaskCompletionSource webHostStartedTcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Initializes a new instance of the <see cref="SelfHostModule{TComponent, TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    protected SelfHostModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<SelfHostModule<TComponent, TPlugin>> logger)
        : base(moduleName, applicationServiceProvider, logger)
    {
        this.ApplicationContext.CancellationToken.Register(() => this.webHostStartedTcs.TrySetResult());
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SelfHostModule{TComponent, TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    protected SelfHostModule(string moduleName, string moduleWebPath, IServiceProvider applicationServiceProvider, ILogger<SelfHostModule<TComponent, TPlugin>> logger)
        : base(moduleName, moduleWebPath, applicationServiceProvider, logger)
    {
        this.ApplicationContext.CancellationToken.Register(() => this.webHostStartedTcs.TrySetResult());
    }

#pragma warning disable S1075 // Intentional loopback default; override through ConfigureSelfHostSettings.
    /// <inheritdoc/>
    public ISelfHostSettings SelfHostSettings { get; set; } = new SelfHostSettings(new Uri("http://localhost:8400"));
#pragma warning restore S1075

    /// <summary>
    /// Gets the web host object.
    /// </summary>
    protected IHost? Host { get; private set; }

    /// <inheritdoc/>
    protected override void ConfigureModule()
    {
        base.ConfigureModule();
        this.ConfigureSelfHostSettings(this.SelfHostSettings);
    }

    /// <inheritdoc/>
    protected override async Task OnStartHostAsync(CancellationToken cancellationToken = default)
    {
        if (this.SelfHostSettings.Url == null)
        {
            this.Logger.LogError("URL is null in SelfHostSettings for {Module}.", this.Name);
            return;
        }

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Starting Web Host for Module: {Module} at {Url}", this.Name, this.SelfHostSettings.Url);
        }

        this.Host = SelfHost.RunAsync(this.SelfHostSettings.Url, this.ApplicationContext, this.ConfigureServicesInternal, this.ConfigureApp, this.ConfigureKestrel, this.ConfigureHost);
        await this.webHostStartedTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        if (this.SelfHostSettings.LaunchBrowser)
        {
            var uriBuilder = new UriBuilder(this.SelfHostSettings.Url);
            if (string.Equals(this.SelfHostSettings.Url.Host, "any", StringComparison.Ordinal))
            {
                uriBuilder.Host = "localhost";
            }

            // Keep optional browser startup fire-and-forget so module startup does not wait for the URL poll.
            _ = Browser.LaunchAsync(uriBuilder.Uri, this.ApplicationContext.CancellationToken, this.SelfHostSettings.BrowserTitle);
        }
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
        var hub = this.ServiceProvider?.GetService<IHubContext<SettingsHub>>();
        if (hub is null)
        {
            return;
        }

        var configs = this.ApplicationContext.ServiceProvider?.GetServices<IComponentConfig>();
        var snapshot = SettingsSnapshot.Create(this.ApplicationContext, configs);
        var task = hub.Clients.All.SendAsync("SettingsUpdated", snapshot, this.ApplicationContext.CancellationToken);
        _ = task.ContinueWith(
            static completedTask => _ = completedTask.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void ConfigureApp(WebApp app)
    {
        this.ConfigureAppInternal(app);
        this.webHostStartedTcs.TrySetResult();

        if (this.SelfHostSettings.Url != null && this.SelfHostSettings.EnableFrameworkHubs)
        {
            app.AddFrameworkHubs(this.WebSettings.GetBaseHref());
            this.ApplicationContext.UserSettingsStoreUpdated += this.ApplicationContext_UserSettingsStoreUpdated;
        }
    }
}
