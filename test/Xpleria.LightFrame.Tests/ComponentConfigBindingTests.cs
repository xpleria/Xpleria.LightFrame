// -------------------------------------------------------------------------------
// <copyright file="ComponentConfigBindingTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Tests for the host-tier compose bridge: descriptor enumeration (instances, never a provider
/// build), file lifecycle at compose, <c>IOptions</c>/<c>IOptionsMonitor</c> binding, and the
/// fail-fast rules.
/// </summary>
public sealed class ComponentConfigBindingTests : IDisposable
{
    private readonly string rootPath;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ComponentConfigBindingTests"/> class,
    /// creating a throwaway config root per test.
    /// </summary>
    public ComponentConfigBindingTests()
    {
        this.rootPath = Path.Combine(Path.GetTempPath(), "lf-bind-" + Guid.NewGuid().ToString("N"));
    }

    /// <summary>
    /// Tests that the pass adds the component file to the configuration and binds the section to
    /// <c>IOptions&lt;T&gt;</c>, with the root resolved from <c>config-root</c>.
    /// </summary>
    [Fact]
    public void ConfigureComponentConfigs_BindsOptions_AndRegistersRoot()
    {
        var services = new ServiceCollection();
        services.AddComponentConfig(new TestUserConfig());
        var configuration = new ConfigurationManager { ["config-root"] = this.rootPath };

        ComponentConfigBinder.ConfigureComponentConfigs(configuration, services);

        var provider = services.BuildServiceProvider();
        var settings = provider.GetRequiredService<IOptions<TestUserSettings>>().Value;
        Assert.Equal("Dark", settings.Theme);
        Assert.Equal("en-US", settings.Language);

        var root = provider.GetRequiredService<IConfigRoot>();
        Assert.Equal(this.rootPath, root.RootPath, ignoreCase: true);
    }

    /// <summary>
    /// Tests that a section value already on disk is what binds (the file is read, not the
    /// defaults).
    /// </summary>
    [Fact]
    public void ConfigureComponentConfigs_BindsExistingFileValue()
    {
        var directory = Path.Combine(this.rootPath, "user");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "user-settings.json"), """{"UserSettings":{"theme":"Light"}}""");

        var services = new ServiceCollection();
        services.AddComponentConfig(new TestUserConfig());
        var configuration = new ConfigurationManager { ["config-root"] = this.rootPath };

        ComponentConfigBinder.ConfigureComponentConfigs(configuration, services);

        var provider = services.BuildServiceProvider();
        Assert.Equal("Light", provider.GetRequiredService<IOptions<TestUserSettings>>().Value.Theme);
    }

    /// <summary>
    /// Tests that a section value set after the pass binds and reloads through
    /// <c>IOptionsMonitor</c> when the component declared <c>ReloadOnChange</c>.
    /// </summary>
    [Fact]
    public async Task ConfigureComponentConfigs_ReloadOnChange_MonitorTracksFile()
    {
        var services = new ServiceCollection();
        services.AddComponentConfig(new TestUserConfig());
        var configuration = new ConfigurationManager { ["config-root"] = this.rootPath };

        ComponentConfigBinder.ConfigureComponentConfigs(configuration, services);

        var provider = services.BuildServiceProvider();
        var monitor = provider.GetRequiredService<IOptionsMonitor<TestUserSettings>>();
        Assert.Equal("Dark", monitor.CurrentValue.Theme);

        var path = Path.Combine(this.rootPath, "user", "user-settings.json");
        File.WriteAllText(path, """{"UserSettings":{"theme":"Light"}}""");

        // The file watcher is asynchronous; poll the monitor instead of assuming an instant push.
        for (var attempt = 0; attempt < 50 && monitor.CurrentValue.Theme != "Light"; attempt++)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        Assert.Equal("Light", monitor.CurrentValue.Theme);
    }

    /// <summary>
    /// Tests that a factory-registered config fails fast — it is not readable before the host is
    /// built, which is exactly when the pass runs.
    /// </summary>
    [Fact]
    public void ConfigureComponentConfigs_FactoryRegistration_FailsFast()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IComponentConfig>(static _ => new TestUserConfig());
        var configuration = new ConfigurationManager { ["config-root"] = this.rootPath };

        Assert.Throws<InvalidOperationException>(() => ComponentConfigBinder.ConfigureComponentConfigs(configuration, services));
    }

    /// <summary>
    /// Tests that two components claiming the same (RelativePath, Format, SectionName) fail fast
    /// instead of last-writer-wins.
    /// </summary>
    [Fact]
    public void ConfigureComponentConfigs_ConflictingSection_FailsFast()
    {
        var services = new ServiceCollection();
        services.AddComponentConfig(new TestUserConfig());
        services.AddComponentConfig(new TestUserConfig());
        var configuration = new ConfigurationManager { ["config-root"] = this.rootPath };

        var exception = Assert.Throws<InvalidOperationException>(() => ComponentConfigBinder.ConfigureComponentConfigs(configuration, services));
        Assert.Contains("UserSettings", exception.Message, StringComparison.Ordinal);
        Assert.Contains("TestUserConfig", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Tests that the pass is a no-op when nothing is registered — store-based consumers are
    /// unaffected.
    /// </summary>
    [Fact]
    public void ConfigureComponentConfigs_NoConfigs_IsNoOp()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationManager();

        ComponentConfigBinder.ConfigureComponentConfigs(configuration, services);

        Assert.Empty(Directory.Exists(this.rootPath) ? Directory.EnumerateFiles(this.rootPath, "*", SearchOption.AllDirectories) : []);
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IConfigRoot));
    }

    /// <summary>
    /// Tests that the fallback root (the framework passes the legacy config folder) is used when
    /// no <c>config-root</c> key is set.
    /// </summary>
    [Fact]
    public void ConfigureComponentConfigs_FallbackRoot_UsedWhenKeyMissing()
    {
        var services = new ServiceCollection();
        services.AddComponentConfig(new TestUserConfig());
        var configuration = new ConfigurationManager();

        ComponentConfigBinder.ConfigureComponentConfigs(configuration, services, this.rootPath);

        Assert.True(File.Exists(Path.Combine(this.rootPath, "user", "user-settings.json")));
        var provider = services.BuildServiceProvider();
        Assert.Equal(this.rootPath, provider.GetRequiredService<IConfigRoot>().RootPath, ignoreCase: true);
    }

    /// <summary>
    /// Tests that the compose pass runs the one-time legacy-store migration against the legacy
    /// config folder (the fallback root) before the lifecycle pass, so the bound values are the
    /// migrated ones and the store renames to <c>.migrated</c>.
    /// </summary>
    [Fact]
    public void ConfigureComponentConfigs_MigratesLegacyStore_InTheFallbackRoot()
    {
        Directory.CreateDirectory(this.rootPath);
        File.WriteAllText(
            Path.Combine(this.rootPath, "user-settings.json"),
            "{\"list\":{\"xpleria.lightframe.tests.fixtures.migratedsettings, xpleria.lightframe.tests, version=9.9.9.9, culture=neutral, publickeytoken=null\":{\"configParameter\":\"from-legacy\"}}}");

        var services = new ServiceCollection();
        services.AddComponentConfig(new MigratedUserConfig());
        var configuration = new ConfigurationManager();

        ComponentConfigBinder.ConfigureComponentConfigs(configuration, services, this.rootPath);

        var provider = services.BuildServiceProvider();
        Assert.Equal("from-legacy", provider.GetRequiredService<IOptions<MigratedSettings>>().Value.ConfigParameter);
        Assert.False(File.Exists(Path.Combine(this.rootPath, "user-settings.json")));
        Assert.True(File.Exists(Path.Combine(this.rootPath, "user-settings.json.migrated")));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Removes the temp config root.
    /// </summary>
    /// <param name="disposing">Whether the object is being disposed.</param>
    private void Dispose(bool disposing)
    {
        if (this.disposed || !disposing)
        {
            return;
        }

        try
        {
            if (Directory.Exists(this.rootPath))
            {
                Directory.Delete(this.rootPath, recursive: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        this.disposed = true;
    }

    /// <summary>
    /// A config with an identity deliberately UNIQUE in the test assembly (the spine scan sweeps
    /// the whole assembly, so fixtures must not collide with each other); the conflicting-section
    /// test constructs the conflict locally by registering <see cref="TestUserConfig"/> twice.
    /// </summary>
    private sealed class ConflictingConfig : ComponentConfig<TestUserSettings>
    {
        public override string RelativePath => "conflicting/user-settings";

        public override string SectionName => "UserSettings";
    }
}
