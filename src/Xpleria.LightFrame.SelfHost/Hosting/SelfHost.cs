// -------------------------------------------------------------------------------
// <copyright file="SelfHost.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SeflHost.Hosting;

using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using Lamar;
using Lamar.Microsoft.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Enums;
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
        if (url is null)
        {
            throw new ArgumentNullException(nameof(url));
        }

        var logger = NLog.LogManager.GetCurrentClassLogger();

        options ??= (o) => { };
        try
        {
            var webHostBuilder = Host.CreateDefaultBuilder()
                .UseLamar()
                .ConfigureWebHostDefaults(CreateWebHostConfigurator<TStartup>(url, hostingEnvironment, options, configureHost))
                .UseEnvironment(hostingEnvironment.ToString());

            var host = webHostBuilder.Build();
            host.RunAsync();
            return host;
        }
        catch (TargetInvocationException e)
        {
            if (e.InnerException?.Message == "Access is denied")
            {
                var urlString = url.ToString();
                urlString = urlString.ElementAt(urlString.Length - 1) != '/' ? urlString + '/' : urlString;

                logger.Error("Error starting Web Service, access is denied.");
#if _WINDOWS
                logger.Error("Use the following command as Administrator to add the user to the Access Control List: \n\nnetsh http add urlacl url={0} user={1}\n", url, System.Security.Principal.WindowsIdentity.GetCurrent().Name);
                logger.Error("For Windows 10, use http://+:port/ instead of http://*:port/");
#endif
            }

            logger.Error(e.Message);
            throw;
        }
        catch (Exception e)
        {
            logger.Error(e.Message);
            throw;
        }
    }

    /// <summary>
    /// Runs the ASP .Net Core web host.
    /// </summary>
    /// <param name="url">The URL at which the web host is to be started.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="configure">The action that configures the application.</param>
    /// <param name="cancellationToken">The cancellation tokenof the application.</param>
    /// <param name="options">The options for the kestrel server.</param>
    /// <param name="configureHost">The action for additional custom host configuration.</param>
    /// <returns>The web host object.</returns>
    public static IHost RunAsync(Uri url, HostingEnvironmentType hostingEnvironment, Action<ServiceRegistry> configureServices, Action<IApplicationBuilder> configure, CancellationToken cancellationToken, Action<KestrelServerOptions>? options = null, Action<IWebHostBuilder>? configureHost = null)
    {
        if (url is null)
        {
            throw new ArgumentNullException(nameof(url));
        }

        var logger = NLog.LogManager.GetCurrentClassLogger();

        options ??= (o) => { };
        try
        {
            var webHostBuilder = new HostBuilder()
                .UseLamar(configureServices)
                .ConfigureWebHost(CreateWebHostConfigurator(url, hostingEnvironment, configure, options, configureHost))
                .UseEnvironment(hostingEnvironment.ToString());

            var host = webHostBuilder.Build();
            host.RunAsync(cancellationToken);
            return host;
        }
        catch (TargetInvocationException e)
        {
            if (e.InnerException?.Message == "Access is denied")
            {
                var urlString = url.ToString();
                urlString = urlString.ElementAt(urlString.Length - 1) != '/' ? urlString + '/' : urlString;

                logger.Error("Error starting Web Service, access is denied.");
#if _WINDOWS
                logger.Error("Use the following command as Administrator to add the user to the Access Control List: \n\nnetsh http add urlacl url={0} user={1}\n", url, System.Security.Principal.WindowsIdentity.GetCurrent().Name);
                logger.Error("For Windows 10, use http://+:port/ instead of http://*:port/");
#endif
            }

            logger.Error(e.Message);
            throw;
        }
        catch (Exception e)
        {
            logger.Error(e.Message);
            throw;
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
    public static IHost RunAsync(Uri url, IApplicationContext applicationContext, Action<ServiceRegistry> configureServices, Action<IApplicationBuilder> configure, Action<KestrelServerOptions>? kestrelServerOptions = null, Action<IWebHostBuilder>? configureHost = null)
    {
        if (applicationContext is null)
        {
            throw new ArgumentNullException(nameof(applicationContext));
        }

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
    public static IHost RunAsync(Uri url, IApplicationStartupConfig applicationStartupConfig, Action<ServiceRegistry> configureServices, Action<IApplicationBuilder> configure, Action<KestrelServerOptions>? kestrelServerOptions = null, Action<IWebHostBuilder>? configureHost = null)
    {
        if (applicationStartupConfig is null)
        {
            throw new ArgumentNullException(nameof(applicationStartupConfig));
        }

        return RunAsync(url, applicationStartupConfig.HostingEnvironment, configureServices, configure, applicationStartupConfig.CancellationToken, kestrelServerOptions, configureHost);
    }

    private static Action<IWebHostBuilder> CreateWebHostConfigurator(Uri url, HostingEnvironmentType hostingEnvironment, Action<IApplicationBuilder> configure, Action<KestrelServerOptions> options, Action<IWebHostBuilder>? configureHost = null)
    {
        return builder =>
        {
            configureHost?.Invoke(builder);
            builder.UseUrls(url.ToString())
                .ConfigureLogging(options => options.ClearProviders())
                .UseKestrel(options)
                .Configure(configure)
                .UseEnvironment(hostingEnvironment.ToString());
        };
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