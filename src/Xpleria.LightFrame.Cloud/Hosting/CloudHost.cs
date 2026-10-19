// -------------------------------------------------------------------------------
// <copyright file="CloudHost.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Cloud.Hosting;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Hosting;
using Xpleria.LightFrame.Service;

/// <summary>
/// A static class used to build and run an ASP .Net Core web host.
/// </summary>
public static class CloudHost
{
    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <typeparam name="TStartup">The startup class to be used.</typeparam>
    /// <param name="hostingEnvironment">The type of hosting environment.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync<TStartup>(HostingEnvironmentType hostingEnvironment)
        where TStartup : class
    {
        ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs());

        try
        {
            var webHostBuilder = Host.CreateDefaultBuilder()
                .ConfigureWebHostDefaults(webHost => CreateWebHostConfigurator<TStartup>(hostingEnvironment).Invoke(webHost))
                .UseEnvironment(hostingEnvironment.ToString());

            var host = webHostBuilder.Build();
            _ = host.RunAsync(); // fire-and-forget by contract; the caller holds the host and stops it
            return host;
        }
        catch (Exception e)
        {
            throw new LightFrameHostStartException(
                "Cloud",
                "Build and start web application",
                new Dictionary<string, string?>
                {
                    ["HostingEnvironment"] = hostingEnvironment.ToString(),
                    ["StartupType"] = typeof(TStartup).FullName,
                    ["HostingModel"] = "generic host with Startup",
                },
                e);
        }
    }

    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="configure">The action that configures the application.</param>
    /// <param name="cancellationToken">The cancellation tokenof the application.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync(HostingEnvironmentType hostingEnvironment, Action<IServiceCollection> configureServices, Action<WebApplication> configure, CancellationToken cancellationToken)
    {
        ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs());

        try
        {
            // Minimal hosting (Phase 5): the host owns the server; the built WebApplication is
            // the IHost the caller holds (it implements both).
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = hostingEnvironment.ToString() });
            configureServices?.Invoke(builder.Services);

            var app = builder.Build();
            configure(app);
            _ = app.RunAsync(cancellationToken); // fire-and-forget by contract; the caller holds the host and stops it
            return app;
        }
        catch (Exception e)
        {
            throw new LightFrameHostStartException(
                "Cloud",
                "Build and start web application",
                new Dictionary<string, string?>
                {
                    ["HostingEnvironment"] = hostingEnvironment.ToString(),
                    ["HostingModel"] = "minimal hosting",
                    ["ConfigureServicesProvided"] = (configureServices is not null).ToString().ToLowerInvariant(),
                    ["ConfigureApplicationProvided"] = (configure is not null).ToString().ToLowerInvariant(),
                    ["CancellationTokenCanCancel"] = cancellationToken.CanBeCanceled.ToString().ToLowerInvariant(),
                },
                e);
        }
    }

    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <param name="applicationContext">The application context.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="configure">The action that configures the application.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync(IApplicationContext applicationContext, Action<IServiceCollection> configureServices, Action<WebApplication> configure)
    {
        return applicationContext is null ? throw new ArgumentNullException(nameof(applicationContext)) : RunAsync(applicationContext.HostingEnvironment, configureServices, configure, applicationContext.CancellationToken);
    }

    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <param name="applicationStartupConfig">The startup config of the application.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="configure">The action that configures the application.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync(IApplicationStartupConfig applicationStartupConfig, Action<IServiceCollection> configureServices, Action<IApplicationBuilder> configure)
    {
        return applicationStartupConfig is null ? throw new ArgumentNullException(nameof(applicationStartupConfig)) : RunAsync(applicationStartupConfig.HostingEnvironment, configureServices, configure, applicationStartupConfig.CancellationToken);
    }

    private static Action<IWebHostBuilder> CreateWebHostConfigurator(HostingEnvironmentType hostingEnvironment, Action<IApplicationBuilder> configure, Action<IWebHostBuilder>? configureHost = null)
    {
        return builder =>
        {
            configureHost?.Invoke(builder);
            builder.UseIIS()
                .ConfigureLogging(options => options.ClearProviders())
                .Configure(configure)
                .UseEnvironment(hostingEnvironment.ToString());
        };
    }

    private static Action<IWebHostBuilder> CreateWebHostConfigurator<TStartup>(HostingEnvironmentType hostingEnvironment, Action<IWebHostBuilder>? configureHost = null)
        where TStartup : class
    {
        return builder =>
        {
            configureHost?.Invoke(builder);
            builder.UseIIS()
                .ConfigureLogging(options => options.ClearProviders())
                .UseStartup<TStartup>()
                .UseEnvironment(hostingEnvironment.ToString());
        };
    }
}