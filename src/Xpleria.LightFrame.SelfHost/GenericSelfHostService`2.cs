// -------------------------------------------------------------------------------
// <copyright file="GenericSelfHostService`2.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost;

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using WebApp = Microsoft.AspNetCore.Builder.WebApplication;
using Microsoft.Extensions.Hosting;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Hosting;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.SelfHost.Config;
using Xpleria.LightFrame.SelfHost.Hosting;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.Web;
using Xpleria.LightFrame.Web.DependencyInjection;

/// <summary>
/// A service class for the application with default settings.
/// </summary>
/// <typeparam name="TApplication">The type of application.</typeparam>
/// <typeparam name="TSelfHostDevConfig">The type of application dev config.</typeparam>
// IDisposable comes from GenericService; re-declaring it on the derived class breaks the dispose
// pattern rule (S3881).
public class GenericSelfHostService<TApplication, TSelfHostDevConfig> : GenericService<TApplication>, IService<TApplication>
    where TApplication : class, ISelfHostApplication, IApplicationContext
    where TSelfHostDevConfig : SelfHostDevConfig, new()
{
    private TSelfHostDevConfig? devConfig;

    /// <summary>
    /// The method that configures the web host.
    /// </summary>
    /// <remarks>
    /// The application's service provider is bound here — at the pipeline moment, before the
    /// application is initialized — because this model-2 path starts its own web host whose
    /// container is the application's provider.
    /// </remarks>
    /// <param name="app">The application builder object that is used to configure the application's request pipeline.</param>
    protected virtual void Configure(WebApp app)
    {
        var application = app.Services.GetService<TApplication>();
        if (application is BaseApplication baseApplication)
        {
            baseApplication.BindServiceProvider(app.Services);
        }

        application?.ConfigureApp(app);
        _ = application?.InitAsync();
    }

    /// <summary>
    /// Configures services for the application.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected virtual void ConfigureServices(IServiceCollection services)
    {
        DefaultWebConfiguration.ConfigureWebServices(services);
        this.ConfigureBaseServices(services);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        // The base disposes the host.
        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override async Task<IServiceProvider> InitApplicationAsync(IApplicationStartupConfig applicationStartupConfig, Action<IServiceCollection>? configureServices = null)
    {
        // Build configuration using the centralized method with switch mappings for
        // --instance/-i and --constants/-c, then reuse it for the base services below.
        var configuration = DefaultConfiguration.BuildConfiguration();

        // Create paths to get config folder path for dev config loading
        var paths = new LightFramePaths(configuration);
        var configFolderPath = paths.ConfigFolderPath;
        var configFilePath = Path.Combine(configFolderPath, paths.ApplicationDevConfigFileName);
        try
        {
            this.devConfig = JsonConfig.GetJsonConfig<TSelfHostDevConfig>(configFilePath);
        }
        catch (Exception e)
        {
            if (Environment.UserInteractive && !Console.IsOutputRedirected)
            {
                Console.WriteLine("Configuration loading failed. Press any key after reviewing the contextual exception...");
                try
                {
                    Console.ReadKey();
                }
                catch (InvalidOperationException)
                {
                    // Keep the contextual configuration exception as the failure reported to callers.
                }
            }

            throw new LightFrameHostStartException(
                "SelfHost",
                "load development configuration",
                new Dictionary<string, string?>
                {
                    ["ConfigurationFile"] = configFilePath,
                    ["SettingsType"] = typeof(TSelfHostDevConfig).FullName,
                    ["ConfigurationDirectory"] = configFolderPath,
                },
                e);
        }

        if (this.devConfig.IpAddress is null || this.devConfig.Port == 0)
        {
            throw new ApplicationException($"Configure the IP Address and Port for the Self Host Application in {configFilePath}");
        }

        if (!IPAddress.TryParse(this.devConfig.IpAddress, out var _))
        {
            throw new ApplicationException($"Could not parse IP Address: {this.devConfig.IpAddress}");
        }

        if (this.devConfig.Port is < 1 or > 65535)
        {
            throw new ApplicationException($"Invalid Port Number: {this.devConfig.Port}");
        }

        var url = "http://" + this.devConfig.IpAddress + ":" + this.devConfig.Port;

        // SelfHost.RunAsync fires its own RunAsync fire-and-forget, so this host is already
        // running when it returns; the base's start moment must not start it a second time.
        this.ServiceHost = SelfHost.RunAsync(new Uri(url), applicationStartupConfig, ConfigureServices, this.Configure);
        this.HostStarted = true;
        this.Application = this.ServiceHost.Services.GetService<TApplication>();
        if (this.Application is BaseApplication baseApplication)
        {
            baseApplication.BindServiceProvider(this.ServiceHost.Services);
        }

        return this.ServiceHost.Services.GetService<IServiceProvider>() ?? throw new ApplicationException("Could not fetch the service provider.");

        void ConfigureServices(IServiceCollection services)
        {
            DefaultWebConfiguration.ConfigureWebServices(services);
            // Use the pre-built configuration to avoid building it twice
            this.ConfigureBaseServices(services, configuration);
            configureServices?.Invoke(services);
        }
    }
}