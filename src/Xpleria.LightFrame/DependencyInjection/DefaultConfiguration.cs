// -------------------------------------------------------------------------------
// <copyright file="DefaultConfiguration.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.DependencyInjection;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xpleria.LightFrame;
using Xpleria.LightFrame.CommandLine;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Reflection;
using Mono.Options;

/// <summary>
/// A class that contains methods for default configurations.
/// </summary>
public static class DefaultConfiguration
{
    /// <summary>
    /// Scans and adds modules to the service registry.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <typeparam name="TApplication">The type of the application.</typeparam>
    public static void AddApplication<TApplication>(IServiceCollection services)
        where TApplication : class, IApplication, IApplicationContext
    {
        services.AddSingleton<TApplication>();
        services.AddSingleton<IApplication>(x => x.GetRequiredService<TApplication>());
        services.AddSingleton<IApplicationContext>(x => x.GetRequiredService<TApplication>());
    }

    /// <summary>
    /// Adds command line options to be used for help text.
    /// </summary>
    /// <param name="services">The service registry.</param>
    public static void AddConsoleHelp(IServiceCollection services)
    {
        services.AddSingleton<IOptionsProvider, BaseApplicationOptions>();
    }

    /// <summary>
    /// Adds logging provided in <see cref="LightFrameLogging.Configure"/> if not null, else adds a simple console logger.
    /// </summary>
    /// <param name="services">The service registry.</param>
    public static void AddLogging(IServiceCollection services)
    {
        services.AddLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddFilter("*", LogLevel.Trace);
            if (LightFrameLogging.Configure is null)
            {
                logging.AddSimpleConsole(o =>
                {
                    o.SingleLine = true;
                    o.TimestampFormat = "HH:mm:ss ";
                });
            }
            else
            {
                LightFrameLogging.Configure(logging);
            }
        });
    }

    /// <summary>
    /// Builds the application configuration from command line args, constants file, environment variables, and appsettings.json.
    /// This is the single place where configuration is built, ensuring consistent switch mappings.
    /// </summary>
    /// <param name="args">Command line arguments. Defaults to Environment.GetCommandLineArgs().</param>
    /// <returns>The built configuration.</returns>
    public static IConfiguration BuildConfiguration(string[]? args = null)
    {
        args ??= Environment.GetCommandLineArgs();

        // Parse --instance/-i and --constants/-c with switch mappings
        string? instance = null;
        string? constantsFile = null;

        var opts = new OptionSet
        {
            { "i|instance=", "The instance of the application.", v => instance = v },
            { "c|constants=", "The path to the constants file to be used.", v => constantsFile = v },
        };

        try
        {
            opts.Parse(args);
        }
        catch (OptionException ex)
        {
            // A malformed argument (e.g. "--instance" without a value) must not silently fall back
            // to the default folder and instance; log it so the operator can see why the argument
            // was ignored.
            var logger = LogFactory.GetLogger(typeof(DefaultConfiguration).FullName!);
            logger.LogError(ex, "Error parsing command line arguments: {message}", ex.Message);
        }

        var builder = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables("LightFrame_");

        // Load the constants file if specified. Only keys the file actually sets are added, so the
        // file cannot override environment variables or appsettings.json with ConstantsConfig
        // defaults for keys it did not mention. It is added after env/appsettings, so a key the
        // file does set wins over them.
        if (!string.IsNullOrEmpty(constantsFile))
        {
            var constantsSettings = ConstantsInitializer.LoadSettingsFromFile(constantsFile);
            if (constantsSettings is not null)
            {
                builder.AddInMemoryCollection(constantsSettings);
            }
        }

        // Add command line args with switch mappings to LightFrame: prefix
        var cmdLineDict = new Dictionary<string, string?>();
        if (!string.IsNullOrEmpty(instance))
        {
            cmdLineDict["LightFrame:Instance"] = instance;
        }

        if (cmdLineDict.Count > 0)
        {
            builder.AddInMemoryCollection(cmdLineDict);
        }

        // Add raw command line args as fallback (without prefix) for backward compatibility
        builder.AddCommandLine(args);

        return builder.Build();
    }

    /// <summary>
    /// Registers the <see cref="ILightFramePaths"/> implementation using the given configuration.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <param name="configuration">The application configuration.</param>
    public static void AddLightFramePaths(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ILightFramePaths>(sp =>
        {
            var defaults = sp.GetService<IOptions<ConstantsConfig>>()?.Value ?? new ConstantsConfig();
            return new LightFramePaths(configuration, defaults);
        });
        services.Configure<ConstantsConfig>(configuration.GetSection("LightFrame"));
    }

    /// <summary>
    /// Scans and adds modules and plugins to the service registry, resolving paths from the DI container.
    /// </summary>
    /// <param name="services">The service registry.</param>
    [Obsolete("The scanner must not build a service provider. Resolve ILightFramePaths and call AddModulesAndPlugins(services, assemblySource, paths) explicitly.")]
    public static void AddModulesAndPlugins(IServiceCollection services)
    {
#pragma warning disable CS0618 // Type or member is obsolete
        AddModulesAndPlugins(services, DefaultAssemblySource.Instance);
#pragma warning restore CS0618
    }

    /// <summary>
    /// Scans and adds modules and plugins to the service registry, resolving paths by building a
    /// throwaway service provider from the registry. Obsolete: build the paths once and pass them
    /// to <see cref="AddModulesAndPlugins(IServiceCollection, IAssemblySource, ILightFramePaths)"/> instead.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <param name="assemblySource">The source used to load each discovered assembly.</param>
    [Obsolete("The scanner must not build a service provider. Resolve ILightFramePaths and call AddModulesAndPlugins(services, assemblySource, paths) explicitly.")]
    public static void AddModulesAndPlugins(IServiceCollection services, IAssemblySource assemblySource)
    {
        var paths = services.BuildServiceProvider().GetRequiredService<ILightFramePaths>();
        AddModulesAndPlugins(services, assemblySource, paths);
    }

    /// <summary>
    /// Scans and adds modules and plugins to the service registry, resolving assemblies through
    /// the given <see cref="IAssemblySource"/>.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <param name="assemblySource">The source used to load each discovered assembly.</param>
    /// <param name="paths">The framework paths, resolved by the caller before this method runs.</param>
    public static void AddModulesAndPlugins(IServiceCollection services, IAssemblySource assemblySource, ILightFramePaths paths)
    {
        // 1. Base directory
        ScanRegistrations<IModule>(services, AppContext.BaseDirectory, assemblySource);
        ScanRegistrations<IPlugin>(services, AppContext.BaseDirectory, assemblySource);
        ScanRegistrations<IComponent>(services, AppContext.BaseDirectory, assemblySource);

        // 2. Modules & Modules/Plugins
        if (!Directory.Exists(paths.ModulesFolderPath))
        {
            return;
        }

        ScanRegistrations<IModule>(services, paths.ModulesFolderPath, assemblySource);
        ScanRegistrations<IComponent>(services, paths.ModulesFolderPath, assemblySource);

        // Do not return early here: a missing Modules/Plugins folder must not skip the
        // per-module scan below.
        if (Directory.Exists(paths.PluginsFolderPath))
        {
            ScanRegistrations<IPlugin>(services, paths.PluginsFolderPath, assemblySource);
        }

        // 3. Modules/{module_name} & Modules/{module_name}/{plugin_name}
        // [Dependencies: Modules/{module_name}/Dependencies & Modules/{module_name}/{plugin_name}/Dependencies]
        var moduleFolders = Directory.GetDirectories(paths.ModulesFolderPath); // Modules/{**module_name}
        foreach (var moduleFolder in moduleFolders)
        {
            ScanRegistrations<IModule>(services, moduleFolder, assemblySource);
            ScanRegistrations<IComponent>(services, moduleFolder, assemblySource);

            // Compare the leaf folder name: GetDirectories returns full paths, so comparing the
            // full path to the bare "Dependencies" name never matched and the folder was scanned.
            var pluginFolders = Directory.GetDirectories(moduleFolder)
                .Where(f => !Path.GetFileName(f).Equals(paths.DependenciesFolderName, StringComparison.OrdinalIgnoreCase));
            foreach (var pluginFolder in pluginFolders)
            {
                ScanRegistrations<IPlugin>(services, pluginFolder, assemblySource);
            }
        }
    }

    private static void ScanRegistrations<TType>(IServiceCollection services, string folder, IAssemblySource assemblySource)
        where TType : class
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        try
        {
            foreach (var dll in Directory.GetFiles(folder, "*.dll"))
            {
                try
                {
                    var assembly = assemblySource.LoadFrom(dll);
                    foreach (var type in assembly.GetTypes().Where(t => typeof(TType).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract))
                    {
                        services.AddSingleton(typeof(TType), type);
                    }
                }
                catch
                {
                    // ignore bad assemblies
                }
            }
        }
        catch (ArgumentException)
        {
        }
    }
}
