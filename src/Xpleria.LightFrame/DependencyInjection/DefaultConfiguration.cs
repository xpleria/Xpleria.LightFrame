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
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Reflection;
using Mono.Options;
using Scrutor;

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
    [Obsolete("Use ServiceCollectionExtensions.ConfigureApplication instead; this shim is removed at the next major version.")]
    public static void AddApplication<TApplication>(IServiceCollection services)
        where TApplication : class, IApplication, IApplicationContext
    {
        services.ConfigureApplication<TApplication>();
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
    public static void AddLogging(IServiceCollection services) => AddLogging(services, null);

    /// <summary>
    /// Adds logging provided in <see cref="LightFrameLogging.Configure"/> if not null, else adds a
    /// simple console logger, and drives category levels from the configuration's
    /// <c>Logging</c> section instead of a hardcoded Trace-everything default.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <param name="configuration">The application configuration whose <c>Logging</c> section
    /// supplies level/category filters (the standard <c>AddConfiguration</c> shape). May be null,
    /// in which case the logging default is used.</param>
    public static void AddLogging(IServiceCollection services, IConfiguration? configuration)
    {
        // Log-to-trace correlation. Measured default: LoggerFactoryOptions.ActivityTrackingOptions
        // is None, so while an Activity is active no TraceId/SpanId reaches any structured sink —
        // a formatter with IncludeScopes=true has nothing to include. Registered with Configure
        // (not PostConfigure) and OR-ed, so an application that assigns the option itself in
        // ConfigureHost still wins; formatters that do not emit scopes are unaffected (the
        // default single-line console does not).
        services.Configure<LoggerFactoryOptions>(options => options.ActivityTrackingOptions |=
            ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId | ActivityTrackingOptions.ParentId);

        services.AddLogging(logging =>
        {
            logging.ClearProviders();

            // Levels are configuration-driven (the "Logging" section in appsettings.json or
            // LightFrame_-prefixed environment variables), not a Trace-everything default. The
            // framework default is the logging default (Information); an operator raises a
            // category from configuration, which reloads on change with the config chain.
            if (configuration is not null)
            {
                logging.AddConfiguration(configuration.GetSection("Logging"));
            }

            // The static hook is obsolete but still honoured: read it once so its getter is not
            // touched again, and let the obsolete marker stay the only behaviour change.
#pragma warning disable CS0618
            var configure = LightFrameLogging.Configure;
#pragma warning restore CS0618

            if (configure is null)
            {
                logging.AddSimpleConsole(o =>
                {
                    o.SingleLine = true;
                    o.TimestampFormat = "HH:mm:ss ";
                });
            }
            else
            {
                configure(logging);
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
            logger.LogError(ex, "Error parsing command line arguments: {Message}", ex.Message);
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
        var cmdLineDict = new Dictionary<string, string?>(StringComparer.Ordinal);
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
    /// The element kinds scanned in the base directory, in registration order.
    /// </summary>
    private static readonly Type[] BaseDirectoryElementKinds = [typeof(IModule), typeof(IPlugin), typeof(IComponent), typeof(IComponentConfig)];

    /// <summary>
    /// The element kinds scanned in a modules folder, in registration order.
    /// </summary>
    private static readonly Type[] ModuleElementKinds = [typeof(IModule), typeof(IComponent), typeof(IComponentConfig)];

    /// <summary>
    /// The element kinds scanned in a plugins folder.
    /// </summary>
    private static readonly Type[] PluginElementKinds = [typeof(IPlugin), typeof(IComponentConfig)];

    /// <summary>
    /// Scans and adds modules and plugins to the service registry, resolving assemblies through
    /// the given <see cref="IAssemblySource"/>. Each discovered assembly is loaded once and its
    /// types registered for every element kind it implements; contract assemblies are never
    /// loaded again, and in the base directory the framework assemblies
    /// (<c>System.*</c>/<c>Microsoft.*</c>) are deferred to the default load context instead of
    /// being loaded and reflected over.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <param name="assemblySource">The source used to load each discovered assembly.</param>
    /// <param name="paths">The framework paths, resolved by the caller before this method runs.</param>
    public static void AddModulesAndPlugins(IServiceCollection services, IAssemblySource assemblySource, ILightFramePaths paths)
    {
        // 1. Base directory — all three element kinds.
        ScanFolder(services, AppContext.BaseDirectory, BaseDirectoryElementKinds, assemblySource, deferFrameworkAssemblies: true);

        // 2. The configured module and plugin roots are independent inputs. A missing modules
        // folder must not skip a separately configured plugins folder.
        var modulesFolderExists = Directory.Exists(paths.ModulesFolderPath);
        if (modulesFolderExists)
        {
            ScanFolder(services, paths.ModulesFolderPath, ModuleElementKinds, assemblySource, deferFrameworkAssemblies: false);
        }

        if (Directory.Exists(paths.PluginsFolderPath))
        {
            ScanFolder(services, paths.PluginsFolderPath, PluginElementKinds, assemblySource, deferFrameworkAssemblies: false);
        }

        // The nested per-module scan below requires a modules root; the standalone plugin scan has
        // already run even when the modules root is absent.
        if (!modulesFolderExists)
        {
            return;
        }

        // 3. Modules/{module_name} & Modules/{module_name}/{plugin_name}
        // [Dependencies: Modules/{module_name}/Dependencies & Modules/{module_name}/{plugin_name}/Dependencies]
        // Sorted for deterministic load order: the same folder set must produce the same
        // pipeline on any machine (web-path conflicts resolve by load order).
        var moduleFolders = Directory.GetDirectories(paths.ModulesFolderPath).OrderBy(static path => path, StringComparer.OrdinalIgnoreCase); // Modules/{**module_name}
        foreach (var moduleFolder in moduleFolders)
        {
            ScanFolder(services, moduleFolder, ModuleElementKinds, assemblySource, deferFrameworkAssemblies: false);

            // Compare the leaf folder name: GetDirectories returns full paths, so comparing the
            // full path to the bare "Dependencies" name never matched and the folder was scanned.
            var pluginFolders = Directory.GetDirectories(moduleFolder)
                .Where(f => !Path.GetFileName(f).Equals(paths.DependenciesFolderName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase);
            foreach (var pluginFolder in pluginFolders)
            {
                ScanFolder(services, pluginFolder, PluginElementKinds, assemblySource, deferFrameworkAssemblies: false);
            }
        }
    }

    /// <summary>
    /// Scans one folder: each <c>*.dll</c> is loaded once through the assembly source and the
    /// loaded types are registered for each of the requested element kinds. Per-type failures
    /// (<see cref="ReflectionTypeLoadException"/>) isolate inside the scan — the types that did
    /// load still register — and a genuinely broken assembly is skipped with a warning rather
    /// than silently swallowed.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <param name="folder">The folder to scan.</param>
    /// <param name="serviceTypes">The element kinds to register, in registration order.</param>
    /// <param name="assemblySource">The source used to load each discovered assembly.</param>
    /// <param name="deferFrameworkAssemblies">Whether framework assemblies are deferred (base-directory scan only).</param>
    private static void ScanFolder(IServiceCollection services, string folder, IReadOnlyList<Type> serviceTypes, IAssemblySource assemblySource, bool deferFrameworkAssemblies)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        var logger = LogFactory.GetLogger(typeof(DefaultConfiguration).FullName!);

        foreach (var dll in Directory.GetFiles(folder, "*.dll").OrderBy(static path => path, StringComparer.OrdinalIgnoreCase))
        {
            // Contract assemblies are unified with the host and never loaded a second time;
            // framework assemblies are deferred to the default load context (which already has
            // them) instead of being loaded and reflected over.
            if (ContractAssemblies.ShouldSkip(dll, deferFrameworkAssemblies))
            {
                continue;
            }

            Assembly assembly;
            try
            {
                assembly = assemblySource.LoadFrom(dll);
            }
            catch (Exception e)
            {
                // A broken assembly (BadImageFormatException, missing file, load failure) must
                // not abort the scan — but it must be visible, not silently swallowed.
                logger.LogWarning(e, "Skipped assembly {Assembly}: {Message}", dll, e.Message);
                continue;
            }

            foreach (var serviceType in serviceTypes)
            {
                // Component configs are registered as instances, not implementation types: the
                // compose pass reads them off the descriptors before the host is built.
                if (serviceType == typeof(IComponentConfig))
                {
                    ScanComponentConfigs(services, assembly, logger);
                    continue;
                }

                // Scrutor populates the registrations. The real runtime assignability check
                // (typeof(TType).IsAssignableFrom) is AssignableTo; per-type load failures are
                // isolated inside Scrutor's type enumeration, which keeps the types it could
                // load and drops the ones it could not.
                services.Scan(scan => scan
                    .FromAssemblies(assembly)
                    .AddClasses(c => c.AssignableTo(serviceType), publicOnly: false)
                    .As(serviceType)
                    .WithSingletonLifetime());
            }
        }
    }

    /// <summary>
    /// Registers the <see cref="IComponentConfig"/> implementations of an assembly as
    /// <b>instances</b> — the compose pass reads them before the host is built, and exactly one
    /// object exists per config (they are stateless metadata with a parameterless constructor;
    /// a type without one is skipped with a warning).
    /// </summary>
    private static void ScanComponentConfigs(IServiceCollection services, Assembly assembly, ILogger logger)
    {
        foreach (var type in GetLoadableTypes(assembly))
        {
            if (!type.IsClass || type.IsAbstract || !typeof(IComponentConfig).IsAssignableFrom(type))
            {
                continue;
            }

            try
            {
                services.AddSingleton(typeof(IComponentConfig), Activator.CreateInstance(type)!);
            }
            catch (Exception e) when (e is MissingMemberException or TargetInvocationException)
            {
                logger.LogWarning(
                    e,
                    "Skipped component config {Type}: component configs must be stateless metadata with a parameterless constructor. {Message}",
                    type.FullName,
                    e.Message);
            }
        }
    }

    /// <summary>
    /// The loadable types of an assembly, isolating per-type load failures: the types that loaded
    /// are kept, the ones that did not are dropped, and the failure never escapes the scan.
    /// </summary>
    private static Type[] GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return [.. ex.Types.Where(static t => t is not null).Select(static t => t!)];
        }
        catch
        {
            return [];
        }
    }
}
