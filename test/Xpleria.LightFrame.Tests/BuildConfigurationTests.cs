// -------------------------------------------------------------------------------
// <copyright file="BuildConfigurationTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Configuration;
using Xpleria.LightFrame;
using Xpleria.LightFrame.DependencyInjection;
using Xunit;

/// <summary>
/// Tests for <see cref="DefaultConfiguration.BuildConfiguration"/> and the environment-variable
/// support in <see cref="LightFramePaths"/>.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class BuildConfigurationTests
{
    /// <summary>
    /// Tests that LightFramePaths reads the instance from an environment variable and that
    /// <see cref="ILightFramePaths.ConfigFolderPath"/> combines base path, folder name and
    /// instance folder.
    /// </summary>
    [Fact]
    public void LightFramePaths_InstanceFolderName_ReadsFromEnvironmentVariable()
    {
        // Set environment variable before building configuration. The prefixed provider maps
        // LightFrame_Instance to the unprefixed "Instance" key.
        Environment.SetEnvironmentVariable("LightFrame_Instance", "env-instance");

        // An absolute base on every OS: D:\apps\state is relative on Linux, where it would now
        // resolve against the working directory (ContentRootResolver).
        var basePath = Path.Combine(Path.GetTempPath(), "apps", "state");
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["LightFrame:ConfigFolderBasePath"] = basePath,
                })
                .AddEnvironmentVariables("LightFrame_")
                .Build();

            var paths = new LightFramePaths(configuration);
            Assert.Equal("env-instance", paths.InstanceFolderName);
            Assert.Equal("env-instance", paths.Instance);

            // ConfigFolderPath = ConfigFolderBasePath / ConfigFolderName / InstanceFolderName
            Assert.Equal(Path.Combine(basePath, "Config", "env-instance"), paths.ConfigFolderPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_Instance", null);
        }
    }

    /// <summary>
    /// Tests that the unprefixed environment-variable fallback works for every key, not just
    /// <c>Instance</c> — e.g. <c>LightFrame_ModulesFolderPath</c> maps to the unprefixed
    /// <c>ModulesFolderPath</c> key and must be read.
    /// </summary>
    [Fact]
    public void LightFramePaths_ReadsUnprefixedEnvironmentVariables()
    {
        Environment.SetEnvironmentVariable("LightFrame_ModulesFolderPath", "EnvModules");
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddEnvironmentVariables("LightFrame_")
                .Build();

            var paths = new LightFramePaths(configuration);
            Assert.Equal("EnvModules", paths.ModulesFolderPath);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_ModulesFolderPath", null);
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
    /// Tests that a constants file only overrides the keys it actually sets: keys it omits must
    /// not push ConstantsConfig defaults over environment variables or appsettings.json.
    /// </summary>
    [Fact]
    public void BuildConfiguration_ConstantsFile_DoesNotOverrideEnvironmentWithDefaults()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "lf-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var constantsFile = Path.Combine(tempDir, "constants.json");
        File.WriteAllText(constantsFile, "{\"instance\": \"custom\"}");

        Environment.SetEnvironmentVariable("LightFrame_ConfigFolderName", "EnvConfig");
        try
        {
            var args = new[] { "app.exe", "--constants=" + constantsFile };
            var configuration = DefaultConfiguration.BuildConfiguration(args);

            // The file set "instance" -> wins over env (later provider).
            Assert.Equal("custom", configuration["LightFrame:Instance"]);

            // The file did NOT set "configFolderName" -> the environment value must survive
            // instead of being clobbered by the ConstantsConfig default "Config".
            Assert.Equal("EnvConfig", configuration["ConfigFolderName"]);
            var paths = new LightFramePaths(configuration);
            Assert.Equal("EnvConfig", paths.ConfigFolderName);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_ConfigFolderName", null);
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
