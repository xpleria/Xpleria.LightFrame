// -------------------------------------------------------------------------------
// <copyright file="ExceptionSpecificityTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.SelfHost;
using Xpleria.LightFrame.SelfHost.Config;
using Xpleria.LightFrame.Service;
using Xunit;

/// <summary>
/// Pins the specific exception contracts for invalid framework configuration.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class ExceptionSpecificityTests
{
    /// <summary>
    /// Duplicate application configuration file names represent an invalid application state.
    /// </summary>
    [Fact]
    public async Task InitConfig_WhenFileNamesMatch_ThrowsInvalidOperationException()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new System.Collections.Generic.Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["ApplicationDevConfigFileName"] = "shared.json",
                ["ApplicationUserSettingsFileName"] = "shared.json",
            })
            .Build();
        var paths = new LightFramePaths(configuration);
        using var provider = new ServiceCollection()
            .AddSingleton<ILightFramePaths>(paths)
            .BuildServiceProvider();
        var application = new ConfigValidationApplication(CreateStartupConfig());
        application.BindServiceProvider(provider);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => application.InitializeConfigAsync());

        Assert.Contains("Dev Config and User Settings file have the same names", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A zero self-host port is an invalid configuration state.
    /// </summary>
    [Fact]
    public Task SelfHost_WhenPortIsZero_ThrowsInvalidOperationException() =>
        AssertSelfHostConfigurationFailureAsync<InvalidOperationException>(
            "127.0.0.1",
            0,
            "Configure the IP Address and Port");

    /// <summary>
    /// A null configured IP address is invalid even when the port is valid.
    /// </summary>
    [Fact]
    public Task SelfHost_WhenAddressIsNull_ThrowsInvalidOperationException() =>
        AssertSelfHostConfigurationFailureAsync<InvalidOperationException>(
            null,
            7230,
            "Configure the IP Address and Port");

    /// <summary>
    /// An unparsable configured IP address reports a format error.
    /// </summary>
    [Fact]
    public Task SelfHost_WhenAddressCannotBeParsed_ThrowsFormatException() =>
        AssertSelfHostConfigurationFailureAsync<FormatException>(
            "not-an-ip",
            7230,
            "Could not parse IP Address: not-an-ip");

    /// <summary>
    /// A configured port outside the supported range is an invalid configuration state.
    /// </summary>
    [Fact]
    public Task SelfHost_WhenPortIsOutOfRange_ThrowsInvalidOperationException() =>
        AssertSelfHostConfigurationFailureAsync<InvalidOperationException>(
            "127.0.0.1",
            65536,
            "Invalid Port Number: 65536");

    private static IApplicationStartupConfig CreateStartupConfig() =>
        new ApplicationStartupConfig(HostingEnvironmentType.Development, ServiceInfo.Default(), CancellationToken.None);

    private static async Task AssertSelfHostConfigurationFailureAsync<TException>(string? ipAddress, int port, string messageFragment)
        where TException : Exception
    {
        const string basePathVariable = "LightFrame_ConfigFolderBasePath";
        const string folderNameVariable = "LightFrame_ConfigFolderName";
        const string instanceVariable = "LightFrame_Instance";
        var previousBasePath = Environment.GetEnvironmentVariable(basePathVariable);
        var previousFolderName = Environment.GetEnvironmentVariable(folderNameVariable);
        var previousInstance = Environment.GetEnvironmentVariable(instanceVariable);
        var basePath = Path.Combine(Path.GetTempPath(), $"LightFrame-{Guid.NewGuid():N}");
        var instance = $"test-{Guid.NewGuid():N}";
        var configFolder = Path.Combine(basePath, "Config", instance);

        try
        {
            Environment.SetEnvironmentVariable(basePathVariable, basePath);
            Environment.SetEnvironmentVariable(folderNameVariable, "Config");
            Environment.SetEnvironmentVariable(instanceVariable, instance);
            Directory.CreateDirectory(configFolder);
            var configJson = new JObject
            {
                ["list"] = new JObject
                {
                    [typeof(SelfHostDevConfig).AssemblyQualifiedName!] = new JObject
                    {
                        ["IpAddress"] = ipAddress is null ? JValue.CreateNull() : JToken.FromObject(ipAddress),
                        ["Port"] = port,
                    },
                },
            }.ToString(Newtonsoft.Json.Formatting.None);
            await File.WriteAllTextAsync(
                Path.Combine(configFolder, "dev-config.json"),
                configJson,
                TestContext.Current.CancellationToken).ConfigureAwait(false);

            var actualConfigFolder = new LightFramePaths(Xpleria.LightFrame.DependencyInjection.DefaultConfiguration.BuildConfiguration()).ConfigFolderPath;
            Assert.Equal(configFolder, actualConfigFolder);

            var service = new ExposedSelfHostService();
            var exception = await Assert.ThrowsAsync<TException>(() => service.InitializeAsync(CreateStartupConfig())).ConfigureAwait(false);

            Assert.Contains(messageFragment, exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable(basePathVariable, previousBasePath);
            Environment.SetEnvironmentVariable(folderNameVariable, previousFolderName);
            Environment.SetEnvironmentVariable(instanceVariable, previousInstance);
            if (Directory.Exists(basePath))
            {
                Directory.Delete(basePath, recursive: true);
            }
        }
    }

    private sealed class ConfigValidationApplication(IApplicationStartupConfig startupConfig)
        : BaseApplication(startupConfig, NullLogger<ConfigValidationApplication>.Instance)
    {
        public Task InitializeConfigAsync() => this.InitConfigAsync();
    }

    private sealed class ExposedSelfHostService : GenericSelfHostService<SelfHostApplication, SelfHostDevConfig>
    {
        public Task<IServiceProvider> InitializeAsync(IApplicationStartupConfig startupConfig) => this.InitApplicationAsync(startupConfig);
    }
}
