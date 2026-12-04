// -------------------------------------------------------------------------------
// <copyright file="LegacyConfigStoreBoundaryTests.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;
using Xunit;

/// <summary>
/// Pins the Newtonsoft/core boundary (owner decision D1, 2026-12-04): the core packages carry no
/// Newtonsoft.Json dependency; the legacy dev-config/user-settings stores work only through the
/// <c>Xpleria.LightFrame.NewtonsoftJson</c> serializer; and an element that declares a legacy
/// config without it fails start-up instead of losing its settings silently.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class LegacyConfigStoreBoundaryTests
{
    /// <summary>
    /// The core runtime, its abstractions and the new configuration package reference no
    /// Newtonsoft.Json assembly; the compatibility package does.
    /// </summary>
    [Fact]
    public void CoreAssemblies_DoNotReferenceNewtonsoft()
    {
        static bool ReferencesNewtonsoft(Type type) => type.Assembly.GetReferencedAssemblies()
            .Any(name => string.Equals(name.Name, "Newtonsoft.Json", StringComparison.Ordinal));

        Assert.False(ReferencesNewtonsoft(typeof(BaseApplication)));
        Assert.False(ReferencesNewtonsoft(typeof(IElementConfig)));
        Assert.False(ReferencesNewtonsoft(typeof(Configuration.IComponentConfig)));
        Assert.True(ReferencesNewtonsoft(typeof(JsonConfig)));
    }

    /// <summary>
    /// With no serializer registered and no element declaring a legacy config, start-up succeeds
    /// and writes no legacy store files.
    /// </summary>
    /// <returns>A task that completes when the test has finished.</returns>
    [Fact]
    public async Task StartAsync_NoSerializerAndNoLegacyConfig_WritesNoLegacyStores()
    {
        await WithConfigRootAsync(async rootPath =>
        {
            using var service = new GenericService<PlainApplication>();
            string? configFolder = null;
            string? serializerType = null;

            var started = await service.StartAsync(
                ServiceInfo.Default(),
                HostingEnvironmentType.Development,
                services => { },
                provider =>
                {
                    configFolder = provider.GetRequiredService<ILightFramePaths>().ConfigFolderPath;
                    serializerType = provider.GetService<IConfigStoreSerializer>()?.GetType().FullName;
                },
                TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.True(started);
            Assert.NotNull(configFolder);
            Assert.Null(serializerType);
            Assert.StartsWith(rootPath, configFolder, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(Path.Combine(configFolder, "dev-config.json")));
            Assert.False(File.Exists(Path.Combine(configFolder, "user-settings.json")));
            Assert.Null(service.Application!.DevConfigStore);
            Assert.Null(service.Application.UserSettingsStore);

            await service.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    /// <summary>
    /// An element that declares a legacy dev config fails start-up when no serializer is
    /// registered, and the failure names the registration that fixes it.
    /// </summary>
    /// <returns>A task that completes when the test has finished.</returns>
    [Fact]
    public async Task StartAsync_LegacyConfigWithoutSerializer_FailsWithGuidance()
    {
        await WithConfigRootAsync(async rootPath =>
        {
            using var service = new GenericService<LegacyConfigApplication>();

            var exception = await Record.ExceptionAsync(() => service.StartAsync(
                ServiceInfo.Default(),
                HostingEnvironmentType.Development,
                services => { },
                provider => { },
                TestContext.Current.CancellationToken)).ConfigureAwait(true);

            Assert.NotNull(exception);
            var guidance = Flatten(exception).OfType<InvalidOperationException>()
                .FirstOrDefault(e => e.Message.Contains(nameof(NewtonsoftJsonServiceCollectionExtensions.AddLightFrameNewtonsoftJson), StringComparison.Ordinal));
            Assert.NotNull(guidance);
            Assert.Contains(nameof(IConfigStoreSerializer), guidance.Message, StringComparison.Ordinal);
        }).ConfigureAwait(true);
    }

    /// <summary>
    /// With the compatibility package registered, the legacy dev-config store is written in the
    /// Newtonsoft format and read back into the element's config on the next start.
    /// </summary>
    /// <returns>A task that completes when the test has finished.</returns>
    [Fact]
    public async Task StartAsync_WithNewtonsoftSerializer_WritesAndReadsTheLegacyStore()
    {
        await WithConfigRootAsync(async rootPath =>
        {
            string devConfigPath;
            using (var first = new GenericService<LegacyConfigApplication>())
            {
                string? configFolder = null;
                var started = await first.StartAsync(
                    ServiceInfo.Default(),
                    HostingEnvironmentType.Development,
                    services => services.AddLightFrameNewtonsoftJson(),
                    provider => configFolder = provider.GetRequiredService<ILightFramePaths>().ConfigFolderPath,
                    TestContext.Current.CancellationToken).ConfigureAwait(true);

                Assert.True(started);
                devConfigPath = Path.Combine(configFolder!, "dev-config.json");
                Assert.True(File.Exists(devConfigPath));
                var written = await File.ReadAllTextAsync(devConfigPath, TestContext.Current.CancellationToken).ConfigureAwait(true);
                // The store key is the assembly-qualified name with a lower-cased first letter.
                Assert.Contains("xpleria.LightFrame.Tests.LegacyConfigStoreBoundaryTests+LegacyProbeDevConfig", written, StringComparison.Ordinal);
                Assert.Contains("\"probeValue\": \"default\"", written, StringComparison.Ordinal);

                await first.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            }

            var edited = (await File.ReadAllTextAsync(devConfigPath, TestContext.Current.CancellationToken).ConfigureAwait(true))
                .Replace("\"probeValue\": \"default\"", "\"probeValue\": \"edited\"", StringComparison.Ordinal);
            await File.WriteAllTextAsync(devConfigPath, edited, TestContext.Current.CancellationToken).ConfigureAwait(true);

            using var second = new GenericService<LegacyConfigApplication>();
            var restarted = await second.StartAsync(
                ServiceInfo.Default(),
                HostingEnvironmentType.Development,
                services => services.AddLightFrameNewtonsoftJson(),
                provider => { },
                TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.True(restarted);
            var devConfig = Assert.IsType<LegacyProbeDevConfig>(second.Application!.ElementConfig.DevConfig);
            Assert.Equal("edited", devConfig.ProbeValue);

            await second.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    /// <summary>
    /// The default element config declares nothing, and only the legacy <c>EmptyJsonConfig</c>
    /// itself (not a derived type) counts as empty — the same name-based rule as before the move.
    /// </summary>
    [Fact]
    public void EmptyElementConfig_IsEmpty_MatchesOnlyThePlaceholders()
    {
        var empty = new EmptyElementConfig();

        Assert.True(EmptyElementConfig.IsEmpty(empty.DevConfig));
        Assert.True(EmptyElementConfig.IsEmpty(empty.UserSettings));
        Assert.True(EmptyElementConfig.IsEmpty(new EmptyJsonConfig()));
        Assert.False(EmptyElementConfig.IsEmpty(new DerivedEmptyConfig()));
        Assert.False(EmptyElementConfig.IsEmpty(new LegacyProbeDevConfig()));
        Assert.Throws<NotSupportedException>(() => empty.DevConfig.UpdateConfig("{}"));
    }

    private static IEnumerable<Exception> Flatten(Exception exception)
    {
        var pending = new Stack<Exception>();
        pending.Push(exception);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            yield return current;
            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    pending.Push(inner);
                }
            }
            else if (current.InnerException is not null)
            {
                pending.Push(current.InnerException);
            }
        }
    }

    private static async Task WithConfigRootAsync(Func<string, Task> body)
    {
        var rootPath = Path.Combine(Path.GetTempPath(), "lf-legacy-boundary-" + Guid.NewGuid().ToString("N"));
        // config-root places the component-config files; ConfigFolderBasePath places the legacy
        // store folder (<base>/Config/<instance>). Both go under the temp root.
        Environment.SetEnvironmentVariable("LightFrame_config-root", rootPath);
        Environment.SetEnvironmentVariable("LightFrame_ConfigFolderBasePath", rootPath);
        try
        {
            await body(rootPath).ConfigureAwait(false);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_config-root", null);
            Environment.SetEnvironmentVariable("LightFrame_ConfigFolderBasePath", null);
            try
            {
                if (Directory.Exists(rootPath))
                {
                    Directory.Delete(rootPath, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Best-effort temp cleanup; a lingering watcher handle must not mask the result.
            }
        }
    }

    /// <summary>
    /// An application with the default (empty) element config.
    /// </summary>
    public sealed class PlainApplication(IApplicationStartupConfig applicationStartupConfig)
        : BaseApplication(applicationStartupConfig, NullLogger<PlainApplication>.Instance)
    {
    }

    /// <summary>
    /// An application that declares a legacy dev config.
    /// </summary>
    public sealed class LegacyConfigApplication(IApplicationStartupConfig applicationStartupConfig)
        : BaseApplication(applicationStartupConfig, NullLogger<LegacyConfigApplication>.Instance)
    {
        /// <inheritdoc/>
        public override IElementConfig ElementConfig { get; protected set; } = new ComponentConfig<LegacyProbeDevConfig, EmptyJsonConfig>();
    }

    /// <summary>
    /// A legacy dev config with one value.
    /// </summary>
    public sealed class LegacyProbeDevConfig : JsonConfig
    {
        /// <summary>
        /// Gets or sets the probe value.
        /// </summary>
        public string ProbeValue { get; set; } = "default";
    }

    /// <summary>
    /// A type derived from the legacy empty config, which is NOT empty.
    /// </summary>
    public sealed class DerivedEmptyConfig : EmptyJsonConfig
    {
        /// <summary>
        /// Gets or sets a value, as a real derived config (e.g. SelfHostDevConfig) has.
        /// </summary>
        public string Value { get; set; } = string.Empty;
    }
}
