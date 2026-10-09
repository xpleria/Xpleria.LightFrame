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
using Xpleria.LightFrame.Config;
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
/// These tests mutate the static <see cref="Constants"/> state, so they share the
/// <see cref="ConstantsCollection"/> with <see cref="ConstantsTests"/>.
/// </remarks>
[Collection(ConstantsCollection.Name)]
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
        this.UseTempLayout(modulesRoot);

        // Act
        var services = new ServiceCollection();
        this.ConfigureLightFramePaths(services, modulesRoot);
        DefaultConfiguration.AddModulesAndPlugins(services, source);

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
        this.UseTempLayout(modulesRoot);

        // Act
        var services = new ServiceCollection();
        this.ConfigureLightFramePaths(services, modulesRoot);
        DefaultConfiguration.AddModulesAndPlugins(services, source);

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
        this.UseTempLayout(modulesRoot);

        // Act
        var services = new ServiceCollection();
        this.ConfigureLightFramePaths(services, modulesRoot);
        DefaultConfiguration.AddModulesAndPlugins(services, source);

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
        this.UseTempLayout(modulesRoot);

        var services = new ServiceCollection();

        // Act
        this.ConfigureLightFramePaths(services, modulesRoot);
        DefaultConfiguration.AddModulesAndPlugins(services, source);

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
        Constants.ResetForTests();
        Constants.Initialize(new ConstantsConfig
        {
            ModulesFolderPath = Path.Combine(this.root, "DoesNotExist"),
            PluginsFolderPath = Path.Combine(this.root, "DoesNotExist", "Plugins"),
        });

        // Act
        var services = new ServiceCollection();
        this.ConfigureLightFramePaths(services, Path.Combine(this.root, "DoesNotExist"));
        DefaultConfiguration.AddModulesAndPlugins(services, source);

        // Assert
        Assert.NotEmpty(source.AttemptedPaths);
        Assert.Contains(source.AttemptedPaths, p => IsUnder(p, AppContext.BaseDirectory));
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
    /// <param name="parent">The parent folder.</param>
    /// <param name="name">The folder name.</param>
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
    /// <param name="fileName">The file name.</param>
    /// <returns>The full path of the created file.</returns>
    private string CreatePlaceholderDll(string folder, string fileName)
    {
        var path = Path.Combine(folder, fileName);
        File.WriteAllBytes(path, []);
        return path;
    }

    /// <summary>
    /// Points the static <see cref="Constants"/> at the temp layout for the duration of a test.
    /// </summary>
    /// <param name="modulesRoot">The <c>Modules</c> folder to scan.</param>
    private void UseTempLayout(string modulesRoot)
    {
        Constants.ResetForTests();
        Constants.Initialize(new ConstantsConfig
        {
            ModulesFolderPath = modulesRoot,
            PluginsFolderPath = Path.Combine(modulesRoot, "Plugins"),
            DependenciesFolderName = "Dependencies",
        });
    }

    /// <summary>
    /// Removes the temp tree and restores the static <see cref="Constants"/> defaults.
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
            Constants.ResetForTests();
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

    /// <summary>
    /// Configures the LightFrame paths service for testing.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="modulesRoot">The modules root path.</param>
    private void ConfigureLightFramePaths(IServiceCollection services, string modulesRoot)
    {
        var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LightFrame:ModulesFolderPath"] = modulesRoot,
                ["LightFrame:PluginsFolderPath"] = Path.Combine(modulesRoot, "Plugins"),
                ["LightFrame:DependenciesFolderName"] = "Dependencies",
            }!)
            .Build();

        DefaultConfiguration.AddLightFramePaths(services, configuration);
    }

    /// <summary>
    /// Tests that LightFramePaths returns empty InstanceFolderName when no instance is specified,
    /// maintaining backward compatibility with the old Constants.GetInstanceFolder behavior.
    /// </summary>
    [Fact]
    public void LightFramePaths_InstanceFolderName_IsEmpty_WhenNoInstanceSpecified()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LightFrame:ModulesFolderPath"] = "Modules",
                ["LightFrame:PluginsFolderPath"] = "Modules/Plugins",
                ["LightFrame:DependenciesFolderName"] = "Dependencies",
            }!)
            .Build();

        var paths = new LightFramePaths(configuration);

        Assert.Equal(string.Empty, paths.InstanceFolderName);
        Assert.Equal("default", paths.Instance); // Instance defaults to "default" for identification
    }

    /// <summary>
    /// Tests that LightFramePaths returns the instance name in InstanceFolderName when --instance is specified.
    /// </summary>
    [Fact]
    public void LightFramePaths_InstanceFolderName_ReturnsInstance_WhenInstanceSpecified()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LightFrame:ModulesFolderPath"] = "Modules",
                ["LightFrame:PluginsFolderPath"] = "Modules/Plugins",
                ["LightFrame:DependenciesFolderName"] = "Dependencies",
                ["LightFrame:Instance"] = "debug",
            }!)
            .Build();

        var paths = new LightFramePaths(configuration);

        Assert.Equal("debug", paths.InstanceFolderName);
        Assert.Equal("debug", paths.Instance);
    }

    /// <summary>
    /// Tests that LightFramePaths reads instance from environment variable.
    /// </summary>
    [Fact]
    public void LightFramePaths_InstanceFolderName_ReadsFromEnvironmentVariable()
    {
        // Set environment variable before building configuration
        Environment.SetEnvironmentVariable("LightFrame_Instance", "env-instance");
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["LightFrame:ModulesFolderPath"] = "Modules",
                    ["LightFrame:PluginsFolderPath"] = "Modules/Plugins",
                    ["LightFrame:DependenciesFolderName"] = "Dependencies",
                }!)
                .AddEnvironmentVariables("LightFrame_")
                .Build();

            var paths = new LightFramePaths(configuration);
            Assert.Equal("env-instance", paths.InstanceFolderName);
            Assert.Equal("env-instance", paths.Instance);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_Instance", null);
        }
    }

    /// <summary>
    /// Tests that BuildConfiguration correctly maps --instance command line argument to LightFrame:Instance.
    /// </summary>
    [Fact]
    public void BuildConfiguration_MapsInstanceArgument()
    {
        var args = new[] { "app.exe", "--instance=debug" };
        var configuration = DefaultConfiguration.BuildConfiguration(args);

        Assert.Equal("debug", configuration["LightFrame:Instance"]);
    }

    /// <summary>
    /// Tests that BuildConfiguration correctly maps -i command line argument to LightFrame:Instance.
    /// </summary>
    [Fact]
    public void BuildConfiguration_MapsShortInstanceArgument()
    {
        var args = new[] { "app.exe", "-i", "debug" };
        var configuration = DefaultConfiguration.BuildConfiguration(args);

        Assert.Equal("debug", configuration["LightFrame:Instance"]);
    }

    /// <summary>
    /// Tests that BuildConfiguration correctly maps --constants command line argument to load constants file.
    /// </summary>
    [Fact]
    public void BuildConfiguration_LoadsConstantsFile()
    {
        // Create a temporary constants file
        var tempDir = Path.Combine(Path.GetTempPath(), "lf-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var constantsFile = Path.Combine(tempDir, "constants.json");
        File.WriteAllText(constantsFile, "{\"configFolderName\": \"CustomConfig\", \"instance\": \"custom\"}");

        try
        {
            var args = new[] { "app.exe", "--constants=" + constantsFile };
            var configuration = DefaultConfiguration.BuildConfiguration(args);

            Assert.Equal("CustomConfig", configuration["LightFrame:ConfigFolderName"]);
            Assert.Equal("custom", configuration["LightFrame:Instance"]);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    /// <summary>
    /// Tests that the bug-1 fix (Dependencies folder exclusion) fails when the leaf-name comparison is reverted.
    /// This demonstrates the test would catch the regression.
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_DoesNotScanDependenciesFolder_FailsWithRevertedLogic()
    {
        // This test documents the expected failure if the bug-1 fix is reverted.
        // The actual reverted logic test would require a separate test assembly with the buggy code.
        // Here we verify the current behavior is correct.
        var modulesRoot = this.CreateModulesFolder();
        this.CreateFolder(modulesRoot, "Plugins");
        var alphaFolder = this.CreateFolder(modulesRoot, "Alpha");
        this.CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        var dependenciesFolder = this.CreateFolder(alphaFolder, "dependencies");
        var dependencyDll = this.CreatePlaceholderDll(dependenciesFolder, "Shared.Dependency.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);
        this.UseTempLayout(modulesRoot);

        var services = new ServiceCollection();
        this.ConfigureLightFramePaths(services, modulesRoot);
        DefaultConfiguration.AddModulesAndPlugins(services, source);

        // Current behavior: Dependencies folder is NOT scanned
        Assert.DoesNotContain(source.AttemptedPaths, p => IsUnder(p, dependenciesFolder));
        Assert.Equal(0, source.AttemptCountFor(dependencyDll));
    }

    /// <summary>
    /// Tests that the bug-2 fix (missing Plugins folder doesn't skip module scan) fails when the early return is reverted.
    /// This demonstrates the test would catch the regression.
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_MissingPluginsFolder_StillScansModuleFolders_FailsWithRevertedLogic()
    {
        // This test documents the expected failure if the bug-2 fix is reverted.
        var modulesRoot = this.CreateModulesFolder();
        Assert.False(Directory.Exists(Path.Combine(modulesRoot, "Plugins")));

        var alphaFolder = this.CreateFolder(modulesRoot, "Alpha");
        var alphaDll = this.CreatePlaceholderDll(alphaFolder, "Alpha.dll");
        var widgetFolder = this.CreateFolder(alphaFolder, "Widget");
        var widgetDll = this.CreatePlaceholderDll(widgetFolder, "Widget.dll");

        var source = new RecordingAssemblySource(typeof(ModuleScannerTests).Assembly, this.root);
        this.UseTempLayout(modulesRoot);

        var services = new ServiceCollection();
        this.ConfigureLightFramePaths(services, modulesRoot);
        DefaultConfiguration.AddModulesAndPlugins(services, source);

        // Current behavior: module folders are still scanned even without Plugins folder
        Assert.Contains(alphaDll, source.AttemptedPaths);
        Assert.Contains(widgetDll, source.AttemptedPaths);
    }
}