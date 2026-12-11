// -------------------------------------------------------------------------------
// <copyright file="SettingsSnapshotTests.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Tests.Fixtures;
using Xpleria.LightFrame.Web.SignalR;
using Xunit;

/// <summary>
/// The settings hub's <c>SettingsUpdated</c> payload carries settings values for both
/// configuration systems. Before this, it sent the legacy store as <c>IJsonConfig</c>, which
/// System.Text.Json serialized as <c>{ schema }</c> only, and it sent <see langword="null"/> when
/// no legacy store was in use.
/// </summary>
public sealed class SettingsSnapshotTests
{
    /// <summary>
    /// A user-editable component config contributes its current options value, camelCased like
    /// every hub payload.
    /// </summary>
    [Fact]
    public void Create_IncludesCurrentComponentConfigValues()
    {
        var services = new ServiceCollection();
        services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
        services.Configure<ProbeSettings>(settings => settings.Theme = "Light");
        using var provider = services.BuildServiceProvider();

        var snapshot = SettingsSnapshot.Create(new TestApplicationContext(provider), [new ProbeComponentConfig(), new ProbeComponentConfig(null, userEditable: false)]);

        var probe = Assert.Single(snapshot.List);
        Assert.Equal(typeof(ProbeSettings).FullName, probe.Key);
        Assert.Equal("Light", probe.Value!["theme"]!.GetValue<string>());
        Assert.Equal("en-US", probe.Value["language"]!.GetValue<string>());
    }

    /// <summary>
    /// A non-user-editable component config is not sent.
    /// </summary>
    [Fact]
    public void Create_OmitsNonUserEditableComponentConfigs()
    {
        using var provider = new ServiceCollection().AddOptions().BuildServiceProvider();

        var snapshot = SettingsSnapshot.Create(new TestApplicationContext(provider), [new ProbeComponentConfig(null, userEditable: false)]);

        Assert.Empty(snapshot.List);
    }

    /// <summary>
    /// A legacy store entry is serialized by its runtime type (its values), without the schema metadata.
    /// </summary>
    [Fact]
    public void Create_IncludesLegacyStoreValuesWithoutSchema()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var store = new ConfigStore();
        store.List["legacy.settings"] = new LegacyUserSettings { Volume = 7 };

        var snapshot = SettingsSnapshot.Create(new TestApplicationContext(provider, userSettingsStore: store), componentConfigs: null);

        var settings = snapshot.List["legacy.settings"]!.AsObject();
        Assert.Equal(7, settings["volume"]!.GetValue<int>());
        Assert.False(settings.ContainsKey("schema"));
    }

    /// <summary>A broken entry does not prevent other settings from being sent.</summary>
    [Fact]
    public void Create_SkipsBrokenLegacyEntry()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var store = new ConfigStore();
        store.List["broken"] = new BrokenSettings();
        store.List["good"] = new LegacyUserSettings { Volume = 7 };
        var snapshot = SettingsSnapshot.Create(new TestApplicationContext(provider, userSettingsStore: store), null);
        Assert.False(snapshot.List.ContainsKey("broken"));
        Assert.Equal(7, snapshot.List["good"]!["volume"]!.GetValue<int>());
    }

    /// <summary>Failures reading component options are isolated and logged with their key.</summary>
    [Fact]
    public void Create_SkipsBrokenComponentAndLogsWarning()
    {
        var logger = new RecordingLogger();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddProvider(logger));
        services.Configure<ProbeSettings>(_ => throw new InvalidOperationException("bad options"));
        using var provider = services.BuildServiceProvider();
        var store = new ConfigStore();
        store.List["good"] = new LegacyUserSettings { Volume = 7 };
        var snapshot = SettingsSnapshot.Create(new TestApplicationContext(provider, userSettingsStore: store), [new ProbeComponentConfig()]);
        Assert.Single(snapshot.List);
        Assert.True(snapshot.List.ContainsKey("good"));
        Assert.Equal(LogLevel.Warning, logger.Level);
        Assert.Contains(typeof(ProbeSettings).FullName!, logger.Message, StringComparison.Ordinal);
        Assert.NotNull(logger.Exception);
    }

    /// <summary>A minimal logger provider for warning assertions.</summary>
    public sealed class RecordingLogger : ILoggerProvider, ILogger
    {
        /// <summary>Gets the last log level.</summary>
        public LogLevel Level { get; private set; }

        /// <summary>Gets the last message.</summary>
        public string Message { get; private set; } = string.Empty;

        /// <summary>Gets the last exception.</summary>
        public Exception? Exception { get; private set; }

        /// <inheritdoc/>
        public ILogger CreateLogger(string categoryName) => this;

        /// <inheritdoc/>
        public void Dispose() { }

        /// <inheritdoc/>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        /// <inheritdoc/>
        public bool IsEnabled(LogLevel logLevel) => true;

        /// <inheritdoc/>
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            this.Level = logLevel;
            this.Message = formatter(state, exception);
            this.Exception = exception;
        }
    }

    /// <summary>Schema metadata is removed under PascalCase serialization too.</summary>
    [Fact]
    public void Create_RemovesPascalCaseSchema()
    {
        var services = new ServiceCollection();
        services.AddSignalR().AddJsonProtocol(o => { o.PayloadSerializerOptions.PropertyNamingPolicy = null; o.PayloadSerializerOptions.PropertyNameCaseInsensitive = false; });
        using var provider = services.BuildServiceProvider();
        var store = new ConfigStore();
        store.List["good"] = new LegacyUserSettings { Volume = 7 };
        var snapshot = SettingsSnapshot.Create(new TestApplicationContext(provider, userSettingsStore: store), null);
        var settings = snapshot.List["good"]!.AsObject();
        Assert.False(settings.ContainsKey("schema"));
        Assert.False(settings.ContainsKey("Schema"));
        Assert.Equal(7, settings["Volume"]!.GetValue<int>());
    }

    /// <summary>A legacy setting with an invalid getter.</summary>
    public sealed class BrokenSettings : JsonConfig
    {
        /// <summary>Gets a value that cannot be read.</summary>
        public int Value => throw new InvalidOperationException(this.GetType().Name);
    }

    /// <summary>
    /// With neither system in use the payload is an empty list, never null.
    /// </summary>
    [Fact]
    public void Create_NothingInUse_SendsAnEmptyList()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();

        var snapshot = SettingsSnapshot.Create(new TestApplicationContext(provider), componentConfigs: null);

        Assert.Empty(snapshot.List);
        Assert.Equal("{\"list\":{}}", JsonSerializer.Serialize(snapshot, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    /// <summary>
    /// A legacy user-settings type.
    /// </summary>
    public sealed class LegacyUserSettings : JsonConfig
    {
        /// <summary>
        /// Gets or sets the volume.
        /// </summary>
        public int Volume { get; set; }
    }
}
