// -------------------------------------------------------------------------------
// <copyright file="ServiceFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Topshelf;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Mono.Options;
using global::Topshelf;
using global::Topshelf.Runtime.DotNetCore;
using Xpleria.LightFrame.CommandLine;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Hosting;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Service;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Topshelf.CommandLine;

/// <summary>
/// A static class used to run an application as a Service using Topshelf.
/// </summary>
[Obsolete("Topshelf is a deprecated hosting path. The generic host replaces it: builder.Services.AddWindowsService() (or AddSystemd()) plus AddHostedService, or the ServiceFactory entry points in Xpleria.LightFrame(.SelfHost), run the same services on Microsoft.Extensions.Hosting. The package is deleted at the next major.")]
public static class ServiceFactory
{
    /// <summary>
    /// Gets the Topshelf command line args.
    /// </summary>
    public static OptionSet TopshelfArgs { get; } = new OptionSet()
    {
        { "topshelf-args=", "The command line arguments for Topshelf. See\nhttp://docs.topshelf-project.com/en/latest/overview/commandline.html", value => { } },
    };

    /// <summary>
    /// Gets the Topshelf command line arguments string.
    /// </summary>
    /// <param name="args">The command line arguments passed when starting the application. <see cref="Environment.GetCommandLineArgs"/>.</param>
    /// <returns>Topshelf command line arguments string.</returns>
    public static string GetTopshelfArgs(string[] args)
    {
        var topshelfArgs = string.Empty;
        new OptionSet()
        {
            { "topshelf-args=", "The command line arguments for Topshelf. See http://docs.topshelf-project.com/en/latest/overview/commandline.html", value => topshelfArgs = value },
        }.Parse(args);

        return topshelfArgs;
    }

    /// <summary>
        /// Starts the service. This call is blocking.
        /// </summary>
        /// <typeparam name="TService">The type of the service.</typeparam>
        /// <param name="serviceInfo">The service information.</param>
        /// <param name="configureServices">The action that configures the services.</param>
        /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
        /// <param name="hostingEnvironment">The hosting environment of the application.</param>
        /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
        public static void Run<TService>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
            where TService : class, IService, new()
        {
        var type = typeof(ServiceFactory);
        var logger = LogFactory.GetLogger(type.FullName ?? type.AssemblyQualifiedName ?? type.Name);

        if (singleInstanceProcess && AbortIfAnotherInstanceIsRunning(logger))
        {
            return;
        }

        serviceInfo ??= ServiceInfo.Default();

        try
        {
            HostFactory.Run(configure =>
            {
                if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
                {
                    configure.UseEnvironmentBuilder(target => new DotNetCoreEnvironmentBuilder(target));
                }

                configure.Service<TService>(s =>
                {
                    s.ConstructUsing(() => new TService());
                    s.WhenStarted((service) => service.StartAsync(serviceInfo, hostingEnvironment, ConfigureServices, onServiceProviderCreated).GetAwaiter().GetResult());
                    s.WhenStopped((service) => service.StopAsync().GetAwaiter().GetResult());
                });

                configure.SetDescription(serviceInfo.Description);
                configure.SetDisplayName(serviceInfo.DisplayName);
                configure.SetServiceName(serviceInfo.Name);

                configure.ApplyCommandLine(GetTopshelfArgs(Environment.GetCommandLineArgs()));
            });
        }
        catch (Exception e)
        {
            throw new LightFrameHostStartException(
                "Topshelf",
                "configure and run service",
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["ServiceType"] = typeof(TService).FullName,
                    ["ServiceName"] = serviceInfo.Name,
                    ["ServiceDisplayName"] = serviceInfo.DisplayName,
                    ["ServiceDescription"] = serviceInfo.Description,
                    ["HostingEnvironment"] = hostingEnvironment.ToString(),
                    ["SingleInstanceProcess"] = singleInstanceProcess.ToString().ToLowerInvariant(),
                    ["ProcessId"] = Process.GetCurrentProcess().Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                },
                e);
        }

        void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IOptionsProvider, TopshelfOptions>();
            configureServices?.Invoke(services);
        }
    }

    /// <summary>
    /// Starts the application. This call is blocking.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void RunApplication<TApplication>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TApplication : BaseApplication, new()
    {
        Run<GenericService<TApplication>>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the service asynchronously and waits until Topshelf stops.
    /// </summary>
    /// <typeparam name="TService">The type of the service.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task that completes when Topshelf stops.</returns>
    public static Task RunAsync<TService>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TService : class, IService, new()
    {
        return Task.Run(() => Run<TService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess));
    }

    /// <summary>
    /// Starts the application asynchronously and waits until Topshelf stops.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application's IServiceProvider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task that completes when Topshelf stops.</returns>
    public static Task RunApplicationAsync<TApplication>(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TApplication : BaseApplication, new()
    {
        return RunAsync<GenericService<TApplication>>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the service.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void RunConsoleApplication(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        Run<ApplicationService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the console application asynchronously and waits until Topshelf stops.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    /// <returns>A task that completes when Topshelf stops.</returns>
    public static Task RunConsoleApplicationAsync(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        return RunAsync<ApplicationService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }

    private static bool AbortIfAnotherInstanceIsRunning(ILogger logger)
    {
        if (Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName).Length <= 1)
        {
            return false;
        }

        logger.LogError("Instance already running! Cannot start Application");
        logger.LogError("Press any key to exit...");
        try
        {
            // Best-effort console wait: blocked under services/containers.
            if (Environment.UserInteractive && !Console.IsOutputRedirected)
            {
                Console.ReadKey();
            }
        }
        catch (InvalidOperationException)
        {
            // Input can become unavailable between the redirection check and ReadKey; continue exiting.
        }

        return true;
    }
}