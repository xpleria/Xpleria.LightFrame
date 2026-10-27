// -------------------------------------------------------------------------------
// <copyright file="GenericServiceSpineTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Spine-level tests through <see cref="GenericService{TApplication}"/> (the real compose: the
/// host builder, LightFrame's configuration chain, base services, the component-config pass and
/// the single <c>Build()</c>) — the seam the component-config tests bypass when they call
/// <see cref="ComponentConfigBinder.ConfigureComponentConfigs"/> directly.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class GenericServiceSpineTests
{
    /// <summary>
    /// Tests that the component-config pass inside <see cref="GenericService{TApplication}.StartAsync"/>
    /// resolves the configuration root from the APPLICATION configuration (command line and
    /// <c>LightFrame_config-root</c> environment included, not just the host builder's default
    /// appsettings chain) — an instance's files must land in that instance's root.
    /// </summary>
    [Fact]
    public async Task StartAsync_ComponentConfigPass_ReadsTheApplicationConfigurationRoot()
    {
        var rootPath = Path.Combine(Path.GetTempPath(), "lf-spine-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("LightFrame_config-root", rootPath);
        try
        {
            using var service = new GenericService<SpineProbeApplication>();
            IOptions<ProbeSettings>? bound = null;
            IConfigRoot? configRoot = null;

            var started = await service.StartAsync(
                ServiceInfo.Default(),
                HostingEnvironmentType.Development,
                // No manual AddComponentConfig: the base-directory scan itself must discover the
                // test assembly's fixtures — this also pins the scan/compose contract.
                services => { },
                provider =>
                {
                    bound = provider.GetRequiredService<IOptions<ProbeSettings>>();
                    configRoot = provider.GetRequiredService<IConfigRoot>();
                },
                TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.True(started);
            Assert.NotNull(bound);
            Assert.Equal("Dark", bound.Value.Theme);
            Assert.Equal("en-US", bound.Value.Language);
            Assert.Equal(rootPath, configRoot!.RootPath, ignoreCase: true);
            Assert.True(File.Exists(Path.Combine(rootPath, "probe", "probe-settings.json")));

            await service.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_config-root", null);
            try
            {
                if (Directory.Exists(rootPath))
                {
                    Directory.Delete(rootPath, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The host may still hold the config file watcher; leak the temp tree rather
                // than fail the test on cleanup.
            }
        }
    }

    /// <summary>
    /// Tests the instance-aware fallback: with <c>LightFrame_Instance</c> and
    /// <c>LightFrame_ConfigFolderBasePath</c> set and NO <c>config-root</c>, the component file
    /// lands under the instance's own <c>Config/{instance}/</c> folder — two instances must not
    /// share config files.
    /// </summary>
    [Fact]
    public async Task StartAsync_InstanceAwareFallback_PutsFilesUnderTheInstanceConfigFolder()
    {
        var basePath = Path.Combine(Path.GetTempPath(), "lf-spine-base-" + Guid.NewGuid().ToString("N"));
        var instanceName = "spine-" + Guid.NewGuid().ToString("N").Substring(0, 12);
        Environment.SetEnvironmentVariable("LightFrame_ConfigFolderBasePath", basePath);
        Environment.SetEnvironmentVariable("LightFrame_Instance", instanceName);
        try
        {
            using var service = new GenericService<SpineProbeApplication>();
            IConfigRoot? configRoot = null;

            var started = await service.StartAsync(
                ServiceInfo.Default(),
                HostingEnvironmentType.Development,
                services => { },
                provider => configRoot = provider.GetRequiredService<IConfigRoot>(),
                TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.True(started);
            var expectedRoot = Path.Combine(basePath, "Config", instanceName);
            Assert.Equal(expectedRoot, configRoot!.RootPath, ignoreCase: true);
            Assert.True(File.Exists(Path.Combine(expectedRoot, "probe", "probe-settings.json")));

            await service.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_ConfigFolderBasePath", null);
            Environment.SetEnvironmentVariable("LightFrame_Instance", null);
            try
            {
                if (Directory.Exists(basePath))
                {
                    Directory.Delete(basePath, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Best-effort temp-directory cleanup; a remaining file handle must not mask test results.
            }
        }
    }

    /// <summary>
    /// The spine configures logging levels from the application configuration: a
    /// <c>LightFrame_Logging__LogLevel__&lt;Category&gt;</c> variable raises exactly that category
    /// on the host's own <see cref="ILoggerFactory"/>, and an unlisted category keeps the logging
    /// default. This pins the host-level wiring in <c>InitApplicationAsync</c> (Phase 6 A1/A2),
    /// which is a different code path from calling <c>DefaultConfiguration.AddLogging</c>
    /// directly — without it, no configuration filter rules are registered at all.
    /// </summary>
    [Fact]
    public async Task StartAsync_LoggingSection_DrivesTheHostsLoggerFactory()
    {
        Environment.SetEnvironmentVariable("LightFrame_Logging__LogLevel__SpineRaised", "Trace");
        try
        {
            using var service = new GenericService<SpineProbeApplication>();
            ILoggerFactory? factory = null;

            var started = await service.StartAsync(
                ServiceInfo.Default(),
                HostingEnvironmentType.Development,
                services => { },
                provider => factory = provider.GetRequiredService<ILoggerFactory>(),
                TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.True(started);
            Assert.NotNull(factory);
            Assert.True(factory.CreateLogger("SpineRaised").IsEnabled(LogLevel.Trace));
            Assert.False(factory.CreateLogger("SpineUnraised").IsEnabled(LogLevel.Trace));

            await service.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_Logging__LogLevel__SpineRaised", null);
        }
    }

    /// <summary>
    /// The spine test's application: the framework <see cref="BaseApplication"/> with no extras —
    /// everything it needs comes from the spine's own registrations.
    /// </summary>
    public sealed class SpineProbeApplication(IApplicationStartupConfig applicationStartupConfig)
        : BaseApplication(applicationStartupConfig, NullLogger<SpineProbeApplication>.Instance)
    {
    }
}
