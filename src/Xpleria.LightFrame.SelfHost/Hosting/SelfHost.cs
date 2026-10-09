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
using System.Linq;
using System.Reflection;
using System.Threading;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Logging;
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
        var logger = LogFactory.GetLogger(typeof(SelfHost).FullName!);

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
            if (e.InnerException?.Message == "Access is denied")
            {
                var urlString = url.ToString();
                urlString = urlString.ElementAt(urlString.Length - 1) != '/' ? urlString + '/' : urlString;

                logger.LogError("Error starting Web Service, access is denied.");
#if _WINDOWS
                logger.LogError("Use the following command as Administrator to add the user to the Access Control List: \n\nnetsh http add urlacl url={0} user={1}\n", url, System.Security.Principal.WindowsIdentity.GetCurrent().Name);
                logger.LogError("For Windows 10, use http://+:port/ instead of http://*:port/");
#endif
            }

            logger.LogError(e, "{message}", e.Message);
            throw;
        }
        catch (Exception e)
        {
            logger.LogError(e, "{message}", e.Message);
            throw;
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
    public static IHost RunAsync(Uri url, HostingEnvironmentType hostingEnvironment, Action<IServiceCollection> configureServices, Action<IApplicationBuilder> configureApp, CancellationToken cancellationToken, Action<KestrelServerOptions>? options = null, Action<IWebHostBuilder>? configureHost = null)
    {
        var logger = LogFactory.GetLogger(typeof(SelfHost).FullName!);

        options ??= (o) => { };
        try
        {
            var webHostBuilder = new HostBuilder()
                .ConfigureServices(configureServices)
                .ConfigureWebHost(CreateWebHostConfigurator(url, hostingEnvironment, options, configureHost, configureApp))
                .UseEnvironment(hostingEnvironment.ToString());

            var host = webHostBuilder.Build();
            _ = host.RunAsync(cancellationToken); // fire-and-forget by contract; the caller holds the host and stops it
            return host;
        }
        catch (TargetInvocationException e)
        {
            if (e.InnerException?.Message == "Access is denied")
            {
                var urlString = url.ToString();
                urlString = urlString.ElementAt(urlString.Length - 1) != '/' ? urlString + '/' : urlString;

                logger.LogError("Error starting Web Service, access is denied.");
#if _WINDOWS
                logger.LogError("Use the following command as Administrator to add the user to the Access Control List: \n\nnetsh http add urlacl url={0} user={1}\n", url, System.Security.Principal.WindowsIdentity.GetCurrent().Name);
                logger.LogError("For Windows 10, use http://+:port/ instead of http://*:port/");
#endif
            }

            logger.LogError(e, "{message}", e.Message);
            throw;
        }
        catch (Exception e)
        {
            logger.LogError(e, "{message}", e.Message);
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
    public static IHost RunAsync(Uri url, IApplicationContext applicationContext, Action<IServiceCollection> configureServices, Action<IApplicationBuilder> configure, Action<KestrelServerOptions>? kestrelServerOptions = null, Action<IWebHostBuilder>? configureHost = null)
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
    public static IHost RunAsync(Uri url, IApplicationStartupConfig applicationStartupConfig, Action<IServiceCollection> configureServices, Action<IApplicationBuilder> configure, Action<KestrelServerOptions>? kestrelServerOptions = null, Action<IWebHostBuilder>? configureHost = null)
    {
        return RunAsync(url, applicationStartupConfig.HostingEnvironment, configureServices, configure, applicationStartupConfig.CancellationToken, kestrelServerOptions, configureHost);
    }

    private static Action<IWebHostBuilder> CreateWebHostConfigurator(Uri url, HostingEnvironmentType hostingEnvironment, Action<KestrelServerOptions> options, Action<IWebHostBuilder>? configureHost = null, Action<IApplicationBuilder>? configureApp = null)
    {
        return builder =>
        {
            configureHost?.Invoke(builder);
            builder.UseUrls(url.ToString())
                .ConfigureLogging(options => options.ClearProviders())
                .UseKestrel(options)
                .UseEnvironment(hostingEnvironment.ToString());

            if (configureApp != null)
            {
                builder.Configure(configureApp);
            }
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