// -------------------------------------------------------------------------------
// <copyright file="ModuleScannerTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Regression tests for module-scanner defects fixed in
/// <c>DependencyInjection/DefaultConfiguration.cs</c>, plus the Phase 3 discovery behaviour of
/// the same scanner (load-once per assembly, per-type fault isolation, non-public element types,
/// and the shared/framework-assembly deferral).
/// </summary>
/// <remarks>
/// Every test passes <c>ILightFramePaths</c> explicitly to the production overload that
/// <c>GenericService.ConfigureBaseServices</c> uses (the <c>BuildServiceProvider</c> fallback
/// overloads were removed in P2, so there is exactly one). None of the tests touch static state.
/// BuildConfiguration and instance-resolution tests live in
/// <see cref="BuildConfigurationTests"/>.
/// </remarks>
public sealed class ModuleScannerTests : IDisposable
{
    private readonly string root;

    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleScannerTests"/> class, creating a
    /// throwaway temp tree for each test.
    /// </summary>
    public ModuleScannerTests()
    {
        this.root = Path.Combine(Path.GetTempPath(), "lf-scan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.root);
    }

    /// <summary>
    /// Tests that a module's <c>Dependencies</c> folder is not scanned for plugins.
    /// </summary>
    /// <remarks>
    /// The bug: <c>Directory.GetDirectories</c> returns full paths, but the old code compared the
    /// full path against the bare name <c>"Dependencies"</c>, so the comparison never matched and
    /// dependency assemblies were scanned and registered as plugins.
    /// </remarks>
    [Fact]
    public void AddModulesAndPlugins_DoesNotScanDependenciesFolder()
    {
        // Arrange: Modules/Alpha/Dependencies, deliberately lower-cased to prove the
        // leaf-name comparison is case-insensitive.
        var modulesRoot = this.CreateModulesFolder();
        CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        var dependenciesFolder = CreateFolder(alphaFolder, "dependencies");
        var dependencyDll = CreatePlaceholderDll(dependenciesFolder, "Shared.Dependency.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert: the dependency assembly was never offered to the assembly source.
        Assert.DoesNotContain(source.AttemptedPaths, p => IsUnder(p, dependenciesFolder));
        Assert.Equal(0, source.AttemptCountFor(dependencyDll));
    }

    /// <summary>
    /// Tests that the <c>Dependencies</c> exclusion matches the leaf folder name exactly, so an
    /// unrelated sibling folder is still scanned.
    /// </summary>
    /// <remarks>
    /// The anti-tautology guard: without this, the test above would also pass if the scanner
    /// simply stopped scanning every subfolder of a module.
    /// </remarks>
    [Fact]
    public void AddModulesAndPlugins_StillScansNonDependenciesSiblingFolder()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        CreateFolder(alphaFolder, "dependencies");
        var pluginFolder = CreateFolder(alphaFolder, "Widget");
        var pluginDll = CreatePlaceholderDll(pluginFolder, "Widget.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert
        Assert.Contains(pluginDll, source.AttemptedPaths, StringComparer.Ordinal);
    }

    /// <summary>
    /// Tests that a missing <c>Modules/Plugins</c> folder does not skip the per-module scan.
    /// </summary>
    /// <remarks>
    /// The bug: the old code did an early <c>return</c> when <c>Modules/Plugins</c> was absent,
    /// which skipped the per-module scan entirely. <c>Modules/Plugins</c> is deliberately absent
    /// from this layout.
    /// </remarks>
    [Fact]
    public void AddModulesAndPlugins_MissingPluginsFolder_StillScansModuleFolders()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        Assert.False(Directory.Exists(Path.Combine(modulesRoot, "Plugins")));

        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        var alphaDll = CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        var widgetFolder = CreateFolder(alphaFolder, "Widget");
        var widgetDll = CreatePlaceholderDll(widgetFolder, "Widget.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert: both the module folder and its plugin subfolder were scanned.
        Assert.Contains(alphaDll, source.AttemptedPaths, StringComparer.Ordinal);
        Assert.Contains(widgetDll, source.AttemptedPaths, StringComparer.Ordinal);
    }

    /// <summary>
    /// Tests that an independently configured plugins folder is scanned even when the modules
    /// folder does not exist.
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_MissingModulesFolder_StillScansIndependentPluginFolder()
    {
        // Arrange: PluginsFolderPath is a valid independent directory, while the modules root is absent.
        var modulesRoot = Path.Combine(this.root, "MissingModules");
        var pluginsRoot = CreateFolder(this.root, "ConfiguredPlugins");
        var pluginDll = CreatePlaceholderDll(pluginsRoot, "Plugin.dll");
        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot, pluginsRoot));

        // Assert: the configured plugin assembly was offered to the source and its plugin registered.
        Assert.Contains(pluginDll, source.AttemptedPaths, StringComparer.Ordinal);
        Assert.Contains(services, d => d.ServiceType == typeof(IPlugin) && d.ImplementationType == typeof(ProbePlugin));
    }

    /// <summary>
    /// Tests that types from the temp layout are actually registered.
    /// </summary>
    /// <remarks>
    /// The anti-tautology guard for the other two tests: they assert on attempted paths, so this
    /// one proves that an attempted path yields a real registration. Without it, a scanner that
    /// registered nothing at all would pass every test in this class.
    /// </remarks>
    [Fact]
    public void AddModulesAndPlugins_RegistersTypesFromScannedFolder()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        var alphaDll = CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        CreateFolder(alphaFolder, "Widget");
        CreatePlaceholderDll(Path.Combine(alphaFolder, "Widget"), "Widget.dll");
        CreateFolder(alphaFolder, "dependencies");
        CreatePlaceholderDll(Path.Combine(alphaFolder, "dependencies"), "Shared.Dependency.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert
        Assert.Contains(alphaDll, source.AttemptedPaths, StringComparer.Ordinal);
        Assert.Contains(services, d => d.ServiceType == typeof(IModule) && d.ImplementationType == typeof(ProbeModule));
        Assert.Contains(services, d => d.ServiceType == typeof(IComponent) && d.ImplementationType == typeof(ProbeComponent));
        Assert.Contains(services, d => d.ServiceType == typeof(IPlugin) && d.ImplementationType == typeof(ProbePlugin));
    }

    /// <summary>
    /// Tests that the base-directory scan still runs and can be observed through the seam.
    /// </summary>
    /// <remarks>
    /// The base-directory scan is what makes discovery work for an application whose modules sit
    /// beside it rather than under <c>Modules/</c>. The shared-assembly filter that will land in
    /// Phase 3 changes this scan, so it needs an existing test to fail against.
    /// </remarks>
    [Fact]
    public void AddModulesAndPlugins_ScansBaseDirectory()
    {
        // Arrange: no Modules folder at all, so only the base-directory scan can run.
        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(Path.Combine(this.root, "DoesNotExist")));

        // Assert
        Assert.NotEmpty(source.AttemptedPaths);
        Assert.Contains(source.AttemptedPaths, p => IsUnder(p, AppContext.BaseDirectory));
    }

    /// <summary>
    /// Tests that a partially loadable assembly isolates the failure per type: the types that
    /// did load still register, and the <see cref="ReflectionTypeLoadException"/> does not escape
    /// the scan. The pre-P3 scanner swallowed the whole assembly (and hid the failure silently).
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_IsolatesTypesThatFailToLoad()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        var alphaDll = CreatePlaceholderDll(alphaFolder, "Alpha.dll");

        var source = new ScriptedAssemblySource();
        // Modules/Alpha is a module folder: scanned for IModule and IComponent (IPlugin is only
        // scanned in Plugins folders), so the loadable types to survive are the probe module and
        // the probe component.
        source.Map(alphaDll, () => new PartiallyLoadableAssembly(typeof(ProbeModule), typeof(ProbeComponent)));

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert: the loadable types survived; the null holes did not abort anything.
        Assert.Contains(services, d => d.ServiceType == typeof(IModule) && d.ImplementationType == typeof(ProbeModule));
        Assert.Contains(services, d => d.ServiceType == typeof(IComponent) && d.ImplementationType == typeof(ProbeComponent));
    }

    /// <summary>
    /// Tests that a genuinely broken assembly (the load itself throws) is skipped with a warning
    /// — visible, not silent — and that the scan continues with its siblings.
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_SkipsBrokenAssembly()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        var alphaDll = CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        var betaFolder = CreateFolder(modulesRoot, "Beta");
        var betaDll = CreatePlaceholderDll(betaFolder, "Beta.dll");

        var source = new ScriptedAssemblySource();
        source.Map(alphaDll, () => throw new InvalidOperationException("the assembly file is not a managed assembly"));
        source.Map(betaDll, () => typeof(ModuleScannerTests).Assembly);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert: the broken assembly was attempted (not hidden from the scan) and did not abort
        // anything — the good sibling's types still registered.
        Assert.Contains(alphaDll, source.AttemptedPaths, StringComparer.Ordinal);
        Assert.Contains(services, d => d.ServiceType == typeof(IModule) && d.ImplementationType == typeof(ProbeModule));
    }

    /// <summary>
    /// Tests that the base-directory scan defers framework assemblies — every
    /// <c>System.*</c>/<c>Microsoft.*</c> assembly and the contract set — to the default load
    /// context instead of loading and reflecting over them (the pre-P3 scanner offered every
    /// dll in the base directory to the loader).
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_BaseDirectoryScan_DefersFrameworkAssemblies()
    {
        // Arrange: no Modules folder, so only the base-directory scan runs. The real test bin
        // (the scanner's AppContext.BaseDirectory) is full of framework assemblies.
        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        DefaultConfiguration.AddModulesAndPlugins(new ServiceCollection(), source, CreatePaths(Path.Combine(this.root, "DoesNotExist")));

        // Assert: everything the scan still offers is a non-framework, non-contract assembly.
        var attemptedUnderBaseDirectory = source.AttemptedPaths.Where(p => IsUnder(p, AppContext.BaseDirectory)).ToList();
        Assert.NotEmpty(attemptedUnderBaseDirectory);

        foreach (var path in attemptedUnderBaseDirectory)
        {
            string? simpleName;
            try
            {
                simpleName = AssemblyName.GetAssemblyName(path).Name;
            }
            catch (BadImageFormatException)
            {
                // Native/unreadable file — the loader reports it; not an assembly deferral case.
                continue;
            }

            if (simpleName is null)
            {
                continue;
            }

            Assert.False(
                simpleName.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
                || simpleName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase)
                || ContractAssemblies.Contains(simpleName),
                $"{simpleName} was reflected over instead of being deferred to the default load context.");
        }
    }

    /// <summary>
    /// Tests that each discovered assembly is loaded once per scan, not once per element kind
    /// (the pre-P3 scanner loaded every module-folder dll twice and every base-directory dll
    /// three times).
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_LoadsEachAssemblyOnce()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        var alphaDll = CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        var widgetFolder = CreateFolder(alphaFolder, "Widget");
        var widgetDll = CreatePlaceholderDll(widgetFolder, "Widget.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        DefaultConfiguration.AddModulesAndPlugins(new ServiceCollection(), source, CreatePaths(modulesRoot));

        // Assert
        Assert.Equal(1, source.AttemptCountFor(alphaDll));
        Assert.Equal(1, source.AttemptCountFor(widgetDll));
    }

    /// <summary>
    /// Tests that non-public (internal) element types still register: assembly scanning has
    /// always registered them (the scan filtered only on <c>IsClass</c>/<c>IsAbstract</c>), so
    /// the Scrutor-based scan must run with <c>publicOnly: false</c>, not the library's
    /// public-only default.
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_RegistersNonPublicTypes()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        CreatePlaceholderDll(alphaFolder, "Alpha.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert
        Assert.Contains(services, d => d.ServiceType == typeof(IComponent) && d.ImplementationType == typeof(InternalProbeComponent));
    }

    /// <summary>
    /// Tests that component configs register as <b>instances</b> (the Phase 4 compose pass reads
    /// them off the descriptors before the host is built — an implementation-type registration
    /// would not carry <c>ImplementationInstance</c>).
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_RegistersComponentConfigsAsInstances()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = CreateFolder(modulesRoot, "Alpha");
        CreatePlaceholderDll(alphaFolder, "Alpha.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert: the probe config is registered as an instance, and every IComponentConfig
        // descriptor is instance-registered (no factories — they cannot be read pre-Build).
        Assert.Contains(services, d => d.ServiceType == typeof(IComponentConfig) && d.ImplementationInstance is ProbeComponentConfig);
        Assert.DoesNotContain(services.Where(d => d.ServiceType == typeof(IComponentConfig)), d => d.ImplementationInstance is null);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    private static bool IsUnder(string path, string root)
    {
        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Builds an <see cref="ILightFramePaths"/> from an in-memory configuration pointing at the
    /// given <c>Modules</c> folder — the way production code creates one, with no static state.
    /// </summary>
    /// <param name="modulesRoot">The <c>Modules</c> folder to scan.</param>
    /// <param name="pluginsRoot">An optional independent plugins folder.</param>
    /// <returns>The paths instance.</returns>
    private static ILightFramePaths CreatePaths(string modulesRoot, string? pluginsRoot = null)
    {
        return new LightFramePaths(CreateConfiguration(modulesRoot, pluginsRoot));
    }

    /// <summary>
    /// Builds the in-memory <c>LightFrame:</c> configuration for the given <c>Modules</c> folder.
    /// </summary>
    /// <param name="modulesRoot">The <c>Modules</c> folder to scan.</param>
    /// <param name="pluginsRoot">An optional independent plugins folder.</param>
    /// <returns>The configuration.</returns>
    private static IConfiguration CreateConfiguration(string modulesRoot, string? pluginsRoot = null)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["LightFrame:ModulesFolderPath"] = modulesRoot,
                ["LightFrame:PluginsFolderPath"] = pluginsRoot ?? Path.Combine(modulesRoot, "Plugins"),
                ["LightFrame:DependenciesFolderName"] = "Dependencies",
            })
            .Build();
    }

    /// <summary>
    /// Creates the <c>Modules</c> folder under the temp root and returns its path.
    /// </summary>
    /// <returns>The full path of the <c>Modules</c> folder.</returns>
    private string CreateModulesFolder()
    {
        return CreateFolder(this.root, "Modules");
    }

    /// <summary>
    /// Creates a folder, including any missing parents.
    /// </summary>
    /// <param name="parent">The parent folder to create the folder under.</param>
    /// <param name="name">The name of the folder.</param>
    /// <returns>The full path of the created folder.</returns>
    private static string CreateFolder(string parent, string name)
    {
        var path = Path.Combine(parent, name);
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Creates an empty placeholder <c>*.dll</c> file and returns its full path.
    /// </summary>
    /// <remarks>
    /// The scan enumerates the real file system, so a placeholder is needed for the path to be
    /// offered at all. <see cref="RecordingAssemblySource"/> never opens the file.
    /// </remarks>
    /// <param name="folder">The folder to create the file in.</param>
    /// <param name="fileName">The name of the file.</param>
    /// <returns>The full path of the created file.</returns>
    private static string CreatePlaceholderDll(string folder, string fileName)
    {
        var path = Path.Combine(folder, fileName);
        File.WriteAllBytes(path, []);
        return path;
    }

    /// <summary>
    /// Removes the temp tree.
    /// </summary>
    /// <param name="disposing">Whether the object is being disposed.</param>
    private void Dispose(bool disposing)
    {
        if (this.disposed)
        {
            return;
        }

        if (disposing)
        {
            try
            {
                if (Directory.Exists(this.root))
                {
                    Directory.Delete(this.root, recursive: true);
                }
            }
            catch (IOException)
            {
                // A load context may still hold a copied assembly open; leave this cleanup best-effort.
            }
        }

        this.disposed = true;
    }
}
