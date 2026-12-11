// -------------------------------------------------------------------------------
// <copyright file="LoggingTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Logging.Serilog;
using Xunit;

/// <summary>
/// Phase 6 Part A: the logging wiring — configuration-driven levels (no Trace-everything
/// default) and the DI-sourced <see cref="LogFactory"/> overloads.
/// </summary>
public sealed class LoggingTests
{
    /// <summary>
    /// Without a configuration section, no category is opened to Trace: the logging default
    /// (Information) applies.
    /// </summary>
    [Fact]
    public void AddLogging_WithoutConfiguration_DoesNotOpenTraceForEveryCategory()
    {
        var services = new ServiceCollection();
        DefaultConfiguration.AddLogging(services);

        using var provider = services.BuildServiceProvider();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Xpleria.Tests.AnyCategory");

        Assert.False(logger.IsEnabled(LogLevel.Trace));
        Assert.False(logger.IsEnabled(LogLevel.Debug));
        Assert.True(logger.IsEnabled(LogLevel.Information));
    }

    /// <summary>
    /// A <c>Logging:LogLevel:Default</c> key moves the floor, proving levels come from
    /// configuration rather than a hardcoded default.
    /// </summary>
    [Fact]
    public void AddLogging_WithLoggingSectionDefault_MovesTheFloor()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Logging:LogLevel:Default"] = "Warning",
            })
            .Build();

        var services = new ServiceCollection();
        DefaultConfiguration.AddLogging(services, configuration);

        using var provider = services.BuildServiceProvider();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Xpleria.Tests.AnyCategory");

        Assert.False(logger.IsEnabled(LogLevel.Information));
        Assert.True(logger.IsEnabled(LogLevel.Warning));
    }

    /// <summary>
    /// A per-category key raises exactly that category, which is the replacement behaviour for
    /// the removed <c>AddFilter("*", LogLevel.Trace)</c>.
    /// </summary>
    [Fact]
    public void AddLogging_WithCategoryKey_RaisesOnlyThatCategory()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Logging:LogLevel:Xpleria.Tests.Raised"] = "Trace",
            })
            .Build();

        var services = new ServiceCollection();
        DefaultConfiguration.AddLogging(services, configuration);

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<ILoggerFactory>();

        Assert.True(factory.CreateLogger("Xpleria.Tests.Raised").IsEnabled(LogLevel.Trace));
        Assert.False(factory.CreateLogger("Xpleria.Tests.Other").IsEnabled(LogLevel.Trace));
    }

    /// <summary>
    /// When a provider supplies an <see cref="ILoggerFactory"/>, the DI overload uses it instead
    /// of the static bootstrap factory.
    /// </summary>
    [Fact]
    public void GetLogger_WithProvider_UsesTheProvidersFactory()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);

        using var provider = services.BuildServiceProvider();
        var logger = LogFactory.GetLogger<LoggingTests>(provider);

        Assert.IsType<NullLogger>(logger);
    }

    /// <summary>
    /// With no factory on the provider, the DI overload falls back to the bootstrap factory
    /// rather than throwing.
    /// </summary>
    [Fact]
    public void GetLogger_WithProviderLackingFactory_FallsBackToBootstrap()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();

        var logger = LogFactory.GetLogger<LoggingTests>(provider);

        Assert.NotNull(logger);
        Assert.IsNotType<NullLogger>(logger);
    }

    /// <summary>
    /// The structured console helper enables log scopes on the JSON formatter, which is what
    /// carries the ambient <c>TraceId</c>/<c>SpanId</c> into the structured record.
    /// </summary>
    [Fact]
    public void AddLightFrameJsonConsole_EnablesScopesAndUtcTimestamps()
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddLightFrameJsonConsole());

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptionsMonitor<JsonConsoleFormatterOptions>>().CurrentValue;

        Assert.True(options.IncludeScopes);
        Assert.True(options.UseUtcTimestamp);
    }

    /// <summary>
    /// The Serilog extension actually takes effect: a Serilog logger provider is registered
    /// alongside the factory. This asserts the wiring, not sink output — no sink is configured by
    /// the parameterless overload.
    /// </summary>
    [Fact]
    public void AddLightFrameSerilog_RegistersSerilogsLoggerProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddLightFrameSerilog());

        using var provider = services.BuildServiceProvider();
        var loggerProviders = provider.GetServices<ILoggerProvider>();

        Assert.Contains(loggerProviders, p => string.Equals(p.GetType().Name, "SerilogLoggerProvider", StringComparison.Ordinal));
    }

    /// <summary>
    /// The configuration overload accepts a <c>Serilog</c> section (empty here) and still wires
    /// Serilog, so a consumer can drive sinks and levels from appsettings.
    /// </summary>
    [Fact]
    public void AddLightFrameSerilog_WithConfiguration_RegistersSerilogsLoggerProvider()
    {
        var configuration = new ConfigurationBuilder().Build();

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddLightFrameSerilog(configuration));

        using var provider = services.BuildServiceProvider();
        var loggerProviders = provider.GetServices<ILoggerProvider>();

        Assert.Contains(loggerProviders, p => string.Equals(p.GetType().Name, "SerilogLoggerProvider", StringComparison.Ordinal));
    }
}
