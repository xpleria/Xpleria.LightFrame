// -------------------------------------------------------------------------------
// <copyright file="ComponentConfigBinder.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The host-tier compose bridge (doc 3.2.9(a) "component config is declared at host level"):
/// enumerates the <see cref="IComponentConfig"/> descriptors the assembly scan and consumer
/// registrations produced, runs the per-section lifecycle pass over their files, adds the files
/// to the host <c>IConfiguration</c>, and binds each component's settings to
/// <c>IOptions&lt;TSettings&gt;</c> — all before the host is built.
/// </summary>
public static class ComponentConfigBinder
{
    /// <summary>
    /// Runs the component-config compose pass. A no-op when no component configs are registered
    /// (the common case for store-based consumers).
    /// </summary>
    /// <param name="configuration">The host configuration (the generic host builder's
    /// <c>Configuration</c> — it is both <c>IConfiguration</c> and <c>IConfigurationBuilder</c>).
    /// Component files are added to it as JSON sources.</param>
    /// <param name="services">The host's service collection, holding the
    /// <see cref="IComponentConfig"/> descriptors.</param>
    /// <param name="fallbackRootPath">The root to use when no <c>config-root</c> key is set; the
    /// framework passes the legacy config folder so the new system works without extra setup.</param>
    public static void ConfigureComponentConfigs(IConfiguration configuration, IServiceCollection services, string? fallbackRootPath = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(services);

        var configs = ReadDescriptors(services);
        if (configs.Count == 0)
        {
            return;
        }

        var rootPath = configuration["config-root"];
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            rootPath = fallbackRootPath ?? throw new InvalidOperationException(
                "The configuration root is not set: provide 'config-root' via the command line (--config-root), the environment (LightFrame_config-root), appsettings.json, or a fallbackRootPath.");
        }

        FailFastOnConflicts(configs);

        var root = new ConfigRoot(rootPath);
        var lifecycle = new ConfigLifecycleManager(root);
        var builder = configuration as IConfigurationBuilder
            ?? throw new InvalidOperationException(
                "The configuration must also be an IConfigurationBuilder (the generic host's Configuration is); the component files are added as sources.");

        // One lifecycle pass per distinct (RelativePath, Format): several components may share
        // one file, each owning its own section. Format is part of the identity.
        foreach (var group in configs.GroupBy(c => (c.RelativePath, c.Format), FileIdentityComparer.Instance))
        {
            var owners = group.ToList();
            var path = lifecycle.EnsureValidConfigFile(owners);
            builder.AddJsonFile(path, optional: false, reloadOnChange: owners.Any(o => o.ReloadOnChange));
        }

        // Publish the root and the manager for consumers (module code resolves IConfigRoot).
        services.AddSingleton<IConfigRoot>(root);
        services.AddSingleton(lifecycle);

        foreach (var component in configs)
        {
            BindByType(services, component.SettingsType, configuration.GetSection(component.SectionName));
        }
    }

    /// <summary>
    /// Reads the <see cref="IComponentConfig"/> descriptors off the collection — inspecting
    /// descriptors, never resolving from a provider.
    /// </summary>
    private static List<IComponentConfig> ReadDescriptors(IServiceCollection services)
    {
        var descriptors = services.Where(d => d.ServiceType == typeof(IComponentConfig)).ToList();
        var configs = new List<IComponentConfig>(descriptors.Count);
        foreach (var descriptor in descriptors)
        {
            switch (descriptor)
            {
                case { ImplementationInstance: IComponentConfig instance }:
                    configs.Add(instance);
                    break;

                case { ImplementationType: { } implementationType }:
                    // Materialize a copy: only valid for stateless configs (parameterless ctor,
                    // no mutable state — see IComponentConfig remarks).
                    configs.Add((IComponentConfig)Activator.CreateInstance(implementationType)!);
                    break;

                default:
                    throw new InvalidOperationException(
                        "IComponentConfig must be registered as an instance or an implementation type (it is read before the host is built), never as a factory. Use AddComponentConfig<TSettings> or rely on the assembly scan.");
            }
        }

        return configs;
    }

    /// <summary>
    /// Fails fast when two components claim the same <c>(RelativePath, Format, SectionName)</c> —
    /// a conflict, not a merge.
    /// </summary>
    private static void FailFastOnConflicts(IReadOnlyList<IComponentConfig> configs)
    {
        var conflicting = configs
            .GroupBy(c => (c.RelativePath, c.Format, c.SectionName), SectionIdentityComparer.Instance)
            .Where(g => g.Count() > 1)
            .Select(g => $"({g.Key.RelativePath}, {g.Key.Format}, {g.Key.SectionName}) claimed by {string.Join(", ", g.Select(c => c.SettingsType.FullName))}")
            .ToList();

        if (conflicting.Count > 0)
        {
            throw new InvalidOperationException(
                "Conflicting component configs — the same (RelativePath, Format, SectionName) is claimed more than once: " + string.Join("; ", conflicting));
        }
    }

    /// <summary>
    /// Binds a settings type to a configuration section without generics: the scan discovers
    /// settings types at runtime, so the binding goes through the one real
    /// <c>Configure(IServiceCollection, IConfiguration)</c> overload. Not trim/AOT safe — assembly
    /// scanning is not either (see doc 2.2.E).
    /// </summary>
    private static void BindByType(IServiceCollection services, Type settingsType, IConfiguration section)
    {
        var method = typeof(OptionsConfigurationServiceCollectionExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(static m =>
                m.Name == nameof(OptionsConfigurationServiceCollectionExtensions.Configure)
                && m.IsGenericMethodDefinition
                && m.GetParameters() is [{ ParameterType: var serviceParameter }, { ParameterType: var configurationParameter }]
                && serviceParameter == typeof(IServiceCollection)
                && configurationParameter == typeof(IConfiguration));

        method.MakeGenericMethod(settingsType).Invoke(null, [services, section]);
    }

    /// <summary>
    /// Case-insensitive comparer over the (RelativePath, Format) file identity.
    /// </summary>
    private sealed class FileIdentityComparer : IEqualityComparer<(string RelativePath, ConfigFileFormat Format)>
    {
        public static readonly FileIdentityComparer Instance = new();

        private FileIdentityComparer()
        {
        }

        public bool Equals((string RelativePath, ConfigFileFormat Format) x, (string RelativePath, ConfigFileFormat Format) y) =>
            string.Equals(x.RelativePath, y.RelativePath, StringComparison.OrdinalIgnoreCase) && x.Format == y.Format;

        public int GetHashCode((string RelativePath, ConfigFileFormat Format) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.RelativePath),
                obj.Format);
    }

    /// <summary>
    /// Case-insensitive comparer over the (RelativePath, Format, SectionName) section identity.
    /// </summary>
    private sealed class SectionIdentityComparer : IEqualityComparer<(string RelativePath, ConfigFileFormat Format, string SectionName)>
    {
        public static readonly SectionIdentityComparer Instance = new();

        private SectionIdentityComparer()
        {
        }

        public bool Equals((string RelativePath, ConfigFileFormat Format, string SectionName) x, (string RelativePath, ConfigFileFormat Format, string SectionName) y) =>
            FileIdentityComparer.Instance.Equals((x.RelativePath, x.Format), (y.RelativePath, y.Format))
            && string.Equals(x.SectionName, y.SectionName, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string RelativePath, ConfigFileFormat Format, string SectionName) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.RelativePath),
                obj.Format,
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.SectionName));
    }
}
