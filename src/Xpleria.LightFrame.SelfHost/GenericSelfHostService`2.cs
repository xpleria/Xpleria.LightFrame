// -------------------------------------------------------------------------------
// <copyright file="GenericSelfHostService`2.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost;

using System;
using System.IO;
using System.Net;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.SelfHost.Config;
using Xpleria.LightFrame.SelfHost.Hosting;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.Web;
using Xpleria.LightFrame.Web.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// A service class for the application with default settings.
/// </summary>
/// <typeparam name="TApplication">The type of application.</typeparam>
/// <typeparam name="TSelfHostDevConfig">The type of application dev config.</typeparam>
public class GenericSelfHostService<TApplication, TSelfHostDevConfig> : GenericService<TApplication>, IService<TApplication>, IDisposable
    where TApplication : class, ISelfHostApplication, IApplicationContext
    where TSelfHostDevConfig : SelfHostDevConfig, new()
{
    private TSelfHostDevConfig? devConfig;
    private IHost? host;

    /// <summary>
    /// The method that configures the web host.
    /// </summary>
    /// <param name="app">The application builder object that is used to configure the application's request pipeline.</param>
    protected virtual void Configure(IApplicationBuilder app)
    {
        var application = app.ApplicationServices.GetService<TApplication>();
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
        base.Dispose(disposing);
        if (disposing)
        {
            this.host?.Dispose();
        }
    }

    /// <inheritdoc/>
            protected override async Task<IServiceProvider> InitApplicationAsync(IApplicationStartupConfig applicationStartupConfig, Action<IServiceCollection>? configureServices = null)
            {
                // Build configuration using centralized method with switch mappings for --instance/-i and --constants/-c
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
                    this.Logger.LogError("Loading config failed due to an exception.");
                    this.Logger.LogError(e, "{message}", e.Message);
                    this.Logger.LogError("Press any key to exit...");
                    Console.ReadKey();
                    throw;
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

                this.host = SelfHost.RunAsync(new Uri(url), applicationStartupConfig, ConfigureServices, this.Configure);
                this.Application = this.host.Services.GetService<TApplication>();
                return this.host.Services.GetService<IServiceProvider>() ?? throw new ApplicationException("Could not fetch the service provider.");

                void ConfigureServices(IServiceCollection services)
                {
                    DefaultWebConfiguration.ConfigureWebServices(services);
                    // Use the pre-built configuration to avoid building it twice
                    this.ConfigureBaseServicesWithConfiguration(services, configuration, applicationStartupConfig);
                    configureServices?.Invoke(services);
                }
            }

            /// <summary>
            /// Configures base services with a pre-built configuration to avoid building it twice.
            /// </summary>
            /// <param name="services">The service collection.</param>
            /// <param name="configuration">The pre-built configuration.</param>
            /// <param name="applicationStartupConfig">The application startup config.</param>
            protected void ConfigureBaseServicesWithConfiguration(IServiceCollection services, IConfiguration configuration, IApplicationStartupConfig applicationStartupConfig)
            {
                try
                {
                    if (applicationStartupConfig is not null)
                    {
                        services.AddSingleton(applicationStartupConfig);
                    }

                    // Register paths first so AssemblyResolver can use them
                    DefaultConfiguration.AddLightFramePaths(services, configuration);

                    // Get paths instance for scanner (avoids BuildServiceProvider in scanner)
                    var paths = new LightFramePaths(configuration);

                    // Set AssemblyResolver paths early, before scanner runs
                    AssemblyResolver.Paths = paths;

                    DefaultConfiguration.AddApplication<TApplication>(services);
                    DefaultConfiguration.AddConsoleHelp(services);
                    // Pass paths to scanner to avoid BuildServiceProvider call
                    DefaultConfiguration.AddModulesAndPlugins(services, DefaultAssemblySource.Instance, paths);
                    this.AddLogging(services);
                }
                catch (Exception e)
                {
                    this.Logger.LogError("Startup failed due to an exception.");
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(e, "{message}", e.Message);
                    }

                    if (e is ReflectionTypeLoadException loadExcption)
                    {
                        foreach (var loaderException in loadExcption.LoaderExceptions ?? [])
                        {
                            if (this.Logger.IsEnabled(LogLevel.Error))
                            {
                                this.Logger.LogError(loaderException, "{message}", loaderException?.Message ?? "Unknown loader exception.");
                            }
                        }
                    }

                    this.Logger.LogError("Press any key to exit...");
                    Console.ReadKey();
                    throw;
                }
            }
        }