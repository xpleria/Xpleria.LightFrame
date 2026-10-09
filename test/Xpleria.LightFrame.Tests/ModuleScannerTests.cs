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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Regression tests for the two module-scanner bugs fixed in
/// <c>DependencyInjection/DefaultConfiguration.cs</c>. Both fixes were previously unprotected:
/// the only test in the repository was <see cref="ConstantsTests"/>, so reverting either fix
/// would have been silent.
/// </summary>
/// <remarks>
/// Every test passes <c>ILightFramePaths</c> explicitly — the same production path
/// <c>GenericService.ConfigureBaseServices</c> uses — and none of them touch the static
/// <see cref="Constants"/> state. BuildConfiguration and instance-resolution tests live in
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
        this.CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = this.CreateFolder(modulesRoot, "Alpha");
        this.CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        var dependenciesFolder = this.CreateFolder(alphaFolder, "dependencies");
        var dependencyDll = this.CreatePlaceholderDll(dependenciesFolder, "Shared.Dependency.dll");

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
        this.CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = this.CreateFolder(modulesRoot, "Alpha");
        this.CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        this.CreateFolder(alphaFolder, "dependencies");
        var pluginFolder = this.CreateFolder(alphaFolder, "Widget");
        var pluginDll = this.CreatePlaceholderDll(pluginFolder, "Widget.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert
        Assert.Contains(pluginDll, source.AttemptedPaths);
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

        var alphaFolder = this.CreateFolder(modulesRoot, "Alpha");
        var alphaDll = this.CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        var widgetFolder = this.CreateFolder(alphaFolder, "Widget");
        var widgetDll = this.CreatePlaceholderDll(widgetFolder, "Widget.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert: both the module folder and its plugin subfolder were scanned.
        Assert.Contains(alphaDll, source.AttemptedPaths);
        Assert.Contains(widgetDll, source.AttemptedPaths);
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
        this.CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = this.CreateFolder(modulesRoot, "Alpha");
        var alphaDll = this.CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        this.CreateFolder(alphaFolder, "Widget");
        this.CreatePlaceholderDll(Path.Combine(alphaFolder, "Widget"), "Widget.dll");
        this.CreateFolder(alphaFolder, "dependencies");
        this.CreatePlaceholderDll(Path.Combine(alphaFolder, "dependencies"), "Shared.Dependency.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        // Act
        var services = new ServiceCollection();
        DefaultConfiguration.AddModulesAndPlugins(services, source, CreatePaths(modulesRoot));

        // Assert
        Assert.Contains(alphaDll, source.AttemptedPaths);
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
    /// Tests that the obsolete no-paths fallback resolves <c>ILightFramePaths</c> from the DI
    /// container. Backward-compatibility only — production code passes paths explicitly so the
    /// scanner never builds a throwaway service provider.
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_WithoutPaths_ResolvesPathsFromServiceProvider()
    {
        // Arrange
        var modulesRoot = this.CreateModulesFolder();
        var alphaFolder = this.CreateFolder(modulesRoot, "Alpha");
        var alphaDll = this.CreatePlaceholderDll(alphaFolder, "Alpha.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);

        var services = new ServiceCollection();
        DefaultConfiguration.AddLightFramePaths(services, CreateConfiguration(modulesRoot));

        // Act
#pragma warning disable CS0618 // Type or member is obsolete — this test pins the fallback itself
        DefaultConfiguration.AddModulesAndPlugins(services, source);
#pragma warning restore CS0618

        // Assert
        Assert.Contains(alphaDll, source.AttemptedPaths);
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
    /// <returns>The paths instance.</returns>
    private static ILightFramePaths CreatePaths(string modulesRoot)
    {
        return new LightFramePaths(CreateConfiguration(modulesRoot));
    }

    /// <summary>
    /// Builds the in-memory <c>LightFrame:</c> configuration for the given <c>Modules</c> folder.
    /// </summary>
    /// <param name="modulesRoot">The <c>Modules</c> folder to scan.</param>
    /// <returns>The configuration.</returns>
    private static IConfiguration CreateConfiguration(string modulesRoot)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LightFrame:ModulesFolderPath"] = modulesRoot,
                ["LightFrame:PluginsFolderPath"] = Path.Combine(modulesRoot, "Plugins"),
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
        return this.CreateFolder(this.root, "Modules");
    }

    /// <summary>
    /// Creates a folder, including any missing parents.
    /// </summary>
    /// <param name="parent">The parent folder to create the folder under.</param>
    /// <param name="name">The name of the folder.</param>
    /// <returns>The full path of the created folder.</returns>
    private string CreateFolder(string parent, string name)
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
    private string CreatePlaceholderDll(string folder, string fileName)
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
            }
        }

        this.disposed = true;
    }
}
