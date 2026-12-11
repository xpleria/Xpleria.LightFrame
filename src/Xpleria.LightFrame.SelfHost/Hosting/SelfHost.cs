// -------------------------------------------------------------------------------
// <copyright file="SelfHost.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost.Hosting;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Hosting;
using Xpleria.LightFrame.Service;

/// <summary>
/// A static class used to build and run an ASP .Net Core web host.
/// </summary>
public static class SelfHost
{
    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <typeparam name="TStartup">The startup class to be used.</typeparam>
    /// <param name="url">The URL at which the web host is to be started.</param>
    /// <param name="hostingEnvironment">The type of hosting environment.</param>
    /// <param name="options">The options for the kestrel server.</param>
    /// <param name="configureHost">The action for additional custom host configuration.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync<TStartup>(Uri url, HostingEnvironmentType hostingEnvironment, Action<KestrelServerOptions>? options = null, Action<IWebHostBuilder>? configureHost = null)
        where TStartup : class
    {
        var hasCustomKestrelOptions = options is not null;

        options ??= (o) => { };
        try
        {
            var webHostBuilder = Host.CreateDefaultBuilder()
                .ConfigureWebHostDefaults(webHost => CreateWebHostConfigurator<TStartup>(url, hostingEnvironment, options, configureHost).Invoke(webHost))
                .UseEnvironment(hostingEnvironment.ToString());

            var host = webHostBuilder.Build();
            _ = host.RunAsync(); // fire-and-forget by contract; the caller holds the host and stops it
            return host;
        }
        catch (TargetInvocationException e)
        {
            throw new LightFrameHostStartException(
                "SelfHost",
                "build and start web host",
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["Url"] = url.ToString(),
                    ["HostingEnvironment"] = hostingEnvironment.ToString(),
                    ["StartupType"] = typeof(TStartup).FullName,
                    ["HostingModel"] = "generic host with Startup",
                    ["KestrelOptionsConfigured"] = hasCustomKestrelOptions.ToString().ToLowerInvariant(),
                    ["ConfigureHostProvided"] = (configureHost is not null).ToString().ToLowerInvariant(),
                    ["UnderlyingCause"] = e.InnerException?.Message,
                    ["NextStep"] = string.Equals(e.InnerException?.Message, "Access is denied", StringComparison.Ordinal)
                        ? "On Windows, run as Administrator: netsh http add urlacl url=<URL>/ user=<current user>. Windows 10 may require http://+:port/ instead of http://*:port/."
                        : null,
                },
                e);
        }
        catch (Exception e)
        {
            throw new LightFrameHostStartException(
                "SelfHost",
                "build and start web host",
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["Url"] = url.ToString(),
                    ["HostingEnvironment"] = hostingEnvironment.ToString(),
                    ["StartupType"] = typeof(TStartup).FullName,
                    ["HostingModel"] = "generic host with Startup",
                    ["KestrelOptionsConfigured"] = hasCustomKestrelOptions.ToString().ToLowerInvariant(),
                    ["ConfigureHostProvided"] = (configureHost is not null).ToString().ToLowerInvariant(),
                },
                e);
        }
    }

    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <param name="url">The URL at which the web host is to be started.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="configureApp">The action that configures the application.</param>
    /// <param name="cancellationToken">The cancellation tokenof the application.</param>
    /// <param name="options">The options for the kestrel server.</param>
    /// <param name="configureHost">The action for additional custom host configuration.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync(Uri url, HostingEnvironmentType hostingEnvironment, Action<IServiceCollection> configureServices, Action<WebApplication> configureApp, CancellationToken cancellationToken, Action<KestrelServerOptions>? options = null, Action<IWebHostBuilder>? configureHost = null)
    {
        var hasCustomKestrelOptions = options is not null;

        options ??= (o) => { };
        try
        {
            // Minimal hosting (Phase 5): the host owns the server; the caller gets the built
            // WebApplication as the IHost (it implements both) and `configureApp` composes the
            // pipeline on it after the load moment.
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = hostingEnvironment.ToString() });
            configureHost?.Invoke(builder.WebHost);
            builder.WebHost.UseUrls(url.ToString()).UseKestrel(options);
            builder.Logging.ClearProviders();

            // No AddConfiguration here: WebApplicationBuilder already registers the "Logging"
            // section for its own logging, so levels are configuration-driven by construction
            // (Phase 6's change was removing the Trace-everything default that overrode them).
            configureServices(builder.Services);

            var app = builder.Build();
            configureApp(app);
            _ = app.RunAsync(cancellationToken); // fire-and-forget by contract; the caller holds the host and stops it
            return app;
        }
        catch (TargetInvocationException e)
        {
            throw new LightFrameHostStartException(
                "SelfHost",
                "build and start web application",
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["Url"] = url.ToString(),
                    ["HostingEnvironment"] = hostingEnvironment.ToString(),
                    ["HostingModel"] = "minimal hosting",
                    ["CancellationTokenCanCancel"] = cancellationToken.CanBeCanceled.ToString().ToLowerInvariant(),
                    ["KestrelOptionsConfigured"] = hasCustomKestrelOptions.ToString().ToLowerInvariant(),
                    ["ConfigureHostProvided"] = (configureHost is not null).ToString().ToLowerInvariant(),
                    ["UnderlyingCause"] = e.InnerException?.Message,
                    ["NextStep"] = string.Equals(e.InnerException?.Message, "Access is denied", StringComparison.Ordinal)
                        ? "On Windows, run as Administrator: netsh http add urlacl url=<URL>/ user=<current user>. Windows 10 may require http://+:port/ instead of http://*:port/."
                        : null,
                },
                e);
        }
        catch (Exception e)
        {
            throw new LightFrameHostStartException(
                "SelfHost",
                "build and start web application",
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["Url"] = url.ToString(),
                    ["HostingEnvironment"] = hostingEnvironment.ToString(),
                    ["HostingModel"] = "minimal hosting",
                    ["CancellationTokenCanCancel"] = cancellationToken.CanBeCanceled.ToString().ToLowerInvariant(),
                    ["KestrelOptionsConfigured"] = hasCustomKestrelOptions.ToString().ToLowerInvariant(),
                    ["ConfigureHostProvided"] = (configureHost is not null).ToString().ToLowerInvariant(),
                },
                e);
        }
    }

    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <param name="url">The URL at which the web host is to be started.</param>
    /// <param name="applicationContext">The application context.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="configure">The action that configures the application.</param>
    /// <param name="kestrelServerOptions">The options for the kestrel server.</param>
    /// <param name="configureHost">The action for additional custom host configuration.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync(Uri url, IApplicationContext applicationContext, Action<IServiceCollection> configureServices, Action<WebApplication> configure, Action<KestrelServerOptions>? kestrelServerOptions = null, Action<IWebHostBuilder>? configureHost = null)
    {
        return RunAsync(url, applicationContext.HostingEnvironment, configureServices, configure, applicationContext.CancellationToken, kestrelServerOptions, configureHost);
    }

    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <param name="url">The URL at which the web host is to be started.</param>
    /// <param name="applicationStartupConfig">The startup config of the application.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="configure">The action that configures the application.</param>
    /// <param name="kestrelServerOptions">The options for the kestrel server.</param>
    /// <param name="configureHost">The action for additional custom host configuration.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync(Uri url, IApplicationStartupConfig applicationStartupConfig, Action<IServiceCollection> configureServices, Action<WebApplication> configure, Action<KestrelServerOptions>? kestrelServerOptions = null, Action<IWebHostBuilder>? configureHost = null)
    {
        return RunAsync(url, applicationStartupConfig.HostingEnvironment, configureServices, configure, applicationStartupConfig.CancellationToken, kestrelServerOptions, configureHost);
    }

    private static Action<IWebHostBuilder> CreateWebHostConfigurator<TStartup>(Uri url, HostingEnvironmentType hostingEnvironment, Action<KestrelServerOptions> options, Action<IWebHostBuilder>? configureHost = null)
        where TStartup : class
    {
        return builder =>
        {
            configureHost?.Invoke(builder);
            builder.UseUrls(url.ToString())
                .ConfigureLogging(options => options.ClearProviders())
                .UseKestrel(options)
                .UseStartup<TStartup>()
                .UseEnvironment(hostingEnvironment.ToString());
        };
    }
}