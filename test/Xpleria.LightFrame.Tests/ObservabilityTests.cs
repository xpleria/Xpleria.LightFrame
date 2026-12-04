// -------------------------------------------------------------------------------
// <copyright file="ObservabilityTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using Mono.Options;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Configuration.Diagnostics;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Diagnostics;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Observability;
using Xpleria.LightFrame.Tests.Fixtures;
using Xpleria.LightFrame.Web.Diagnostics;
using Xunit;

/// <summary>
/// Phase 6 Part B: the observability surface — the framework health check's status mapping, the
/// <c>/health</c> endpoint over a real server, OTLP configuration binding, and the two properties
/// that make structured logs carry <c>TraceId</c>/<c>SpanId</c>.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class ObservabilityTests
{
    /// <summary>
    /// A pre-canceled health request returns a canceled task without resolving the framework state.
    /// </summary>
    [Fact]
    public async Task HealthCheck_PreCanceledToken_ReturnsCanceledTaskWithoutEnumeration()
    {
        var check = new LightFrameHealthCheck(new TestApplicationContext(new ThrowOnResolveServiceProvider()));
        var token = new CancellationToken(canceled: true);
        var task = check.CheckHealthAsync(new HealthCheckContext(), token);

        Assert.True(task.IsCanceled);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    /// <summary>
    /// The health check reports the framework's own state: loaded modules and enabled plugins make
    /// it healthy, with the counts available as data.
    /// </summary>
    [Fact]
    public async Task HealthCheck_LoadedModulesAndEnabledPlugins_IsHealthy()
    {
        var result = await CheckAsync(
            [new FakeModule("Alpha", isLoaded: true), new FakeModule("Beta", isLoaded: true)],
            [new FakePlugin("One", isEnabled: true)]);

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal(2, result.Data["modules.total"]);
        Assert.Equal(2, result.Data["modules.loaded"]);
        Assert.Equal(1, result.Data["plugins.total"]);
        Assert.Equal(1, result.Data["plugins.enabled"]);
        Assert.False(result.Data.ContainsKey("modules.pending"));
        Assert.False(result.Data.ContainsKey("plugins.disabled"));
    }

    /// <summary>
    /// A module that has not completed its load step is Unhealthy — the framework is not
    /// functional — and the pending module is named in the data.
    /// </summary>
    [Fact]
    public async Task HealthCheck_PendingModule_IsUnhealthyAndNamesIt()
    {
        var result = await CheckAsync(
            [new FakeModule("Alpha", isLoaded: true), new FakeModule("Slow", isLoaded: false)],
            []);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Equal(1, result.Data["modules.loaded"]);
        Assert.Equal(new[] { "Slow" }, Assert.IsAssignableFrom<IEnumerable<string>>(result.Data["modules.pending"]).ToArray());
    }

    /// <summary>
    /// A disabled plugin is Degraded, not Unhealthy — the framework is up and an owner is
    /// deliberately off — and the disabled plugin is named in the data.
    /// </summary>
    [Fact]
    public async Task HealthCheck_DisabledPlugin_IsDegradedAndNamesIt()
    {
        var result = await CheckAsync(
            [new FakeModule("Alpha", isLoaded: true)],
            [new FakePlugin("On", isEnabled: true), new FakePlugin("Off", isEnabled: false)]);

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Equal(1, result.Data["plugins.enabled"]);
        Assert.Equal(new[] { "Off" }, Assert.IsAssignableFrom<IEnumerable<string>>(result.Data["plugins.disabled"]).ToArray());
    }

    /// <summary>
    /// Precedence: a pending module outranks a disabled plugin, so a half-loaded framework never
    /// reports merely Degraded.
    /// </summary>
    [Fact]
    public async Task HealthCheck_PendingModuleAndDisabledPlugin_IsUnhealthy()
    {
        var result = await CheckAsync(
            [new FakeModule("Slow", isLoaded: false)],
            [new FakePlugin("Off", isEnabled: false)]);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    /// <summary>
    /// With no modules or plugins registered the check is Healthy with zero counts — it does not
    /// invent a degraded state out of an empty container.
    /// </summary>
    [Fact]
    public async Task HealthCheck_NoElements_IsHealthyWithZeroCounts()
    {
        var result = await CheckAsync([], []);

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal(0, result.Data["modules.total"]);
        Assert.Equal(0, result.Data["plugins.total"]);
    }

    /// <summary>
    /// The framework's logging registration turns on activity tracking. Measured platform default
    /// is <c>None</c>, so without this no sink can carry TraceId/SpanId at all.
    /// </summary>
    [Fact]
    public void AddLogging_EnablesActivityTracking()
    {
        var services = new ServiceCollection();
        DefaultConfiguration.AddLogging(services);

        using var provider = services.BuildServiceProvider();
        var tracking = provider.GetRequiredService<IOptions<LoggerFactoryOptions>>().Value.ActivityTrackingOptions;

        Assert.True(tracking.HasFlag(ActivityTrackingOptions.TraceId));
        Assert.True(tracking.HasFlag(ActivityTrackingOptions.SpanId));
        Assert.True(tracking.HasFlag(ActivityTrackingOptions.ParentId));
    }

    /// <summary>
    /// The opt-in JSON console formatter emits scopes; without that the tracked ids are computed
    /// and then dropped.
    /// </summary>
    [Fact]
    public void AddLightFrameJsonConsole_IncludesScopes()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddLightFrameJsonConsole());

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<JsonConsoleFormatterOptions>>().Value;

        Assert.True(options.IncludeScopes);
        Assert.True(options.UseUtcTimestamp);
    }

    /// <summary>
    /// End to end, on the real output: a log record written inside an <see cref="Activity"/>,
    /// through the framework's logging registration and its JSON console formatter, carries the
    /// trace and span ids.
    /// </summary>
    [Fact]
    public void JsonConsoleInsideAnActivity_EmitsTraceIdAndSpanId()
    {
        const string Marker = "lf-correlation-marker";
        var original = Console.Out;
        var captured = new StringWriter();

        Console.SetOut(captured);
        try
        {
            var services = new ServiceCollection();
            DefaultConfiguration.AddLogging(services);
            services.AddLogging(builder => builder.AddLightFrameJsonConsole());

            var provider = services.BuildServiceProvider();
            try
            {
                var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Xpleria.Tests.Correlation");

                using var source = new ActivitySource("Xpleria.Tests.Correlation");
                using var listener = new ActivityListener
                {
                    ShouldListenTo = candidate => string.Equals(candidate.Name, "Xpleria.Tests.Correlation", StringComparison.Ordinal),
                    Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                };
                ActivitySource.AddActivityListener(listener);

                using (source.StartActivity("unit-of-work"))
                {
                    logger.LogInformation("{Marker} {Value}", Marker, 42);
                }
            }
            finally
            {
                // Disposing the provider flushes the console provider's queue.
                provider.Dispose();
            }
        }
        finally
        {
            Console.SetOut(original);
        }

        var lines = captured.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains(lines, line => line.Contains(Marker, StringComparison.Ordinal)
            && line.Contains("\"TraceId\"", StringComparison.Ordinal)
            && line.Contains("\"SpanId\"", StringComparison.Ordinal));
    }

    /// <summary>
    /// A real framework span is sent as OTLP/HTTP protobuf to a loopback HTTP collector.
    /// </summary>
    [Fact]
    public async Task AddLightFrameObservability_DeliversTraceThroughOtlpHttpProtobuf()
    {
        using var portProbe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        var port = ((System.Net.IPEndPoint)portProbe.LocalEndpoint).Port;
        portProbe.Stop();

        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        using var captureTimeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        captureTimeout.CancelAfter(TimeSpan.FromSeconds(5));
        var captureTask = CaptureOtlpRequestAsync(listener, captureTimeout.Token);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Observability:Otlp:Endpoint"] = $"http://127.0.0.1:{port}/v1/traces",
                ["Observability:Otlp:Protocol"] = "HttpProtobuf",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLightFrameObservability(configuration);

        using var serviceProvider = services.BuildServiceProvider();
        var tracerProvider = serviceProvider.GetRequiredService<TracerProvider>();
        using (var activity = LightFrameDiagnostics.Hosting.StartActivity("contract.otlp.delivery"))
        {
            Assert.NotNull(activity);
            activity.SetTag("contract.marker", "direct-otlp");
        }

        Assert.True(tracerProvider.ForceFlush());
        var request = await captureTask;
        Assert.Equal("/v1/traces", request.Path);
        Assert.Equal("application/x-protobuf", request.ContentType);
        Assert.Contains("contract.otlp.delivery", Encoding.UTF8.GetString(request.Body), StringComparison.Ordinal);
        Assert.NotEmpty(request.Body);
    }

    /// <summary>
    /// The OTLP exporter is configured from configuration, not hardcoded: endpoint (with scheme),
    /// protocol by name, headers and timeout all reach the exporter's options.
    /// </summary>
    [Fact]
    public void AddLightFrameObservability_BindsTheOtlpExporterFromConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Observability:Otlp:Endpoint"] = "http://collector.example:4317",
                ["Observability:Otlp:Protocol"] = "Grpc",
                ["Observability:Otlp:Headers"] = "x-api-key=abc",
                ["Observability:Otlp:TimeoutMilliseconds"] = "7000",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLightFrameObservability(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<OtlpExporterOptions>>().Value;

        Assert.Equal(new Uri("http://collector.example:4317"), options.Endpoint);
        Assert.Equal(OtlpExportProtocol.Grpc, options.Protocol);
        Assert.Equal(7000, options.TimeoutMilliseconds);
        Assert.NotNull(options.Headers);
        Assert.Contains("x-api-key=abc", string.Join(";", options.Headers), StringComparison.Ordinal);
    }

    /// <summary>
    /// <c>Observability:Otlp:Enabled=false</c> leaves the exporter unconfigured, so nothing is
    /// sent; the exporter's own default endpoint is what remains. This is the switch a run without
    /// a collector uses.
    /// </summary>
    [Fact]
    public void AddLightFrameObservability_ExporterDisabled_LeavesTheEndpointAtItsDefault()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Observability:Otlp:Enabled"] = "false",
                ["Observability:Otlp:Endpoint"] = "http://collector.example:4317",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLightFrameObservability(configuration);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<OtlpExporterOptions>>().Value;

        Assert.Equal(new Uri("http://localhost:4317/"), options.Endpoint);
    }

    /// <summary>
    /// The health check is registered under the framework's name, so a consumer's report shows it
    /// alongside their own checks.
    /// </summary>
    [Fact]
    public void AddLightFrameObservability_RegistersTheFrameworkHealthCheck()
    {
        var services = new ServiceCollection();

        // The check reads the framework's loaded state, so it genuinely needs the application
        // context: a host always has one, and this bare container has to supply it.
        services.AddSingleton<IApplicationContext>(static provider => new TestApplicationContext(provider));
        services.AddLightFrameObservability();

        using var provider = services.BuildServiceProvider();
        var registrations = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;

        var registration = Assert.Single(registrations, r => string.Equals(r.Name, LightFrameObservabilityExtensions.HealthCheckName, StringComparison.Ordinal));
        Assert.Equal(typeof(LightFrameHealthCheck), registration.Factory(provider).GetType());
    }

    /// <summary>
    /// End to end over a real server: <c>/health</c> answers 200 with the loaded framework state
    /// as JSON, so the endpoint reports real state rather than a bare word.
    /// </summary>
    [Fact]
    public async Task HealthEndpoint_OverAServer_ReportsLoadedFrameworkStateAsJson()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            // No collector in the test: register everything except the OTLP exporter.
            ["Observability:Otlp:Enabled"] = "false",
        });

        builder.Services.AddSingleton<IModule>(new FakeModule("Alpha", isLoaded: true));
        builder.Services.AddSingleton<IModule>(new FakeModule("Beta", isLoaded: true));
        builder.Services.AddSingleton<IPlugin>(new FakePlugin("One", isEnabled: true));
        builder.Services.AddSingleton<IApplicationContext>(static provider => new TestApplicationContext(provider));
        builder.AddLightFrameObservability();

        var app = builder.Build();
        app.UseRouting();
        app.MapLightFrameHealth();

        await app.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        try
        {
            var client = app.GetTestClient();
            var response = await client.GetAsync("/health", TestContext.Current.CancellationToken).ConfigureAwait(true);
            var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("\"status\":\"Healthy\"", body, StringComparison.Ordinal);
            Assert.Contains("\"name\":\"application\"", body, StringComparison.Ordinal);
            Assert.Contains("\"modules.total\":2", body, StringComparison.Ordinal);
            Assert.Contains("\"plugins.enabled\":1", body, StringComparison.Ordinal);
        }
        finally
        {
            await app.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            await app.DisposeAsync().ConfigureAwait(true);
        }
    }

    /// <summary>
    /// The name contract a consumer depends on: <c>AddSource</c>/<c>AddMeter</c> with the
    /// framework's wildcard prefix must match each subsystem's source, including the configuration
    /// package's, which is a standalone library and therefore spells the name out literally.
    /// </summary>
    [Fact]
    public void FrameworkSources_AreMatchedByTheWildcardRegistration()
    {
        var spans = new List<string>();
        using var provider = Sdk.CreateTracerProviderBuilder()
            .AddSource(LightFrameDiagnostics.SourcePrefix + "*")
            .AddProcessor(new CollectingProcessor(spans))
            .Build();

        // Names prefixed 'contract.' deliberately: this test pins the SOURCE names, and using the
        // production activity names would put spans into any other test's process-wide collector.
        using (LightFrameDiagnostics.Hosting.StartActivity("contract.hosting"))
        {
            // Starting and disposing this activity is the source-name contract under test.
        }

        using (LightFrameDiagnostics.Logging.StartActivity("contract.logging"))
        {
            // Starting and disposing this activity is the source-name contract under test.
        }

        using (LightFrameConfigurationDiagnostics.Configuration.StartActivity("contract.configuration"))
        {
            // Starting and disposing this activity is the source-name contract under test.
        }

        using (LightFrameWebDiagnostics.Web.StartActivity("contract.web"))
        {
            // Starting and disposing this activity is the source-name contract under test.
        }

        // A snapshot: this provider records every activity on the framework sources, including other
        // tests' on other threads.
        var seen = spans.ToArray();
        Assert.Contains("contract.hosting", seen, StringComparer.Ordinal);
        Assert.Contains("contract.logging", seen, StringComparer.Ordinal);
        Assert.Contains("contract.configuration", seen, StringComparer.Ordinal);
        Assert.Contains("contract.web", seen, StringComparer.Ordinal);
    }

    /// <summary>
    /// With a base endpoint (no signal path) over OTLP/HTTP, every signal reaches the collector
    /// on its own standard path: a framework span on <c>/v1/traces</c>, a framework metric on
    /// <c>/v1/metrics</c> and a log record on <c>/v1/logs</c>.
    /// </summary>
    /// <returns>A task that completes when the test has finished.</returns>
    [Fact]
    public async Task AddLightFrameObservability_BaseEndpoint_DeliversTracesMetricsAndLogsOnTheirOwnPaths()
    {
        var port = GetFreeLoopbackPort();
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        using var captureTimeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        captureTimeout.CancelAfter(TimeSpan.FromSeconds(10));
        var captured = new System.Collections.Concurrent.ConcurrentQueue<CapturedOtlpRequest>();
        var captureLoop = CaptureAllOtlpRequestsAsync(listener, captured, captureTimeout.Token);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["Observability:Otlp:Endpoint"] = $"http://127.0.0.1:{port}",
                ["Observability:Otlp:Protocol"] = "HttpProtobuf",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLightFrameObservability(configuration);

        await using (var serviceProvider = services.BuildServiceProvider())
        {
            var tracerProvider = serviceProvider.GetRequiredService<TracerProvider>();
            var meterProvider = serviceProvider.GetRequiredService<MeterProvider>();
            var loggerProvider = serviceProvider.GetRequiredService<LoggerProvider>();

            using (LightFrameDiagnostics.Hosting.StartActivity("contract.otlp.all-signals"))
            {
                LightFrameDiagnostics.ModulesLoaded.Add(1);
                serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Xpleria.Tests.Otlp")
                    .LogWarning("contract.otlp.log-marker");
            }

            Assert.True(tracerProvider.ForceFlush());
            Assert.True(meterProvider.ForceFlush());
            Assert.True(loggerProvider.ForceFlush());

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (captured.Select(static r => r.Path).Distinct(StringComparer.Ordinal).Count() < 3 && DateTime.UtcNow < deadline)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken).ConfigureAwait(true);
            }
        }

        await captureTimeout.CancelAsync().ConfigureAwait(true);
        await captureLoop.ConfigureAwait(true);

        var requests = captured.ToArray();
        var byPath = requests.GroupBy(static r => r.Path, StringComparer.Ordinal).ToDictionary(static g => g.Key, static g => g.ToList(), StringComparer.Ordinal);
        Assert.True(
            byPath.ContainsKey("/v1/traces") && byPath.ContainsKey("/v1/metrics") && byPath.ContainsKey("/v1/logs"),
            "Paths received: " + string.Join(", ", byPath.Keys));
        Assert.Contains(byPath["/v1/traces"], static r => Encoding.UTF8.GetString(r.Body).Contains("contract.otlp.all-signals", StringComparison.Ordinal));
        Assert.Contains(byPath["/v1/metrics"], static r => Encoding.UTF8.GetString(r.Body).Contains(LightFrameDiagnostics.ModulesLoadedInstrument, StringComparison.Ordinal));
        Assert.Contains(byPath["/v1/logs"], static r => Encoding.UTF8.GetString(r.Body).Contains("contract.otlp.log-marker", StringComparison.Ordinal));
        Assert.All(requests, static r => Assert.Equal("application/x-protobuf", r.ContentType));
    }

    private sealed record CapturedOtlpRequest(string Path, string? ContentType, byte[] Body);

    private static int GetFreeLoopbackPort()
    {
        using var portProbe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        var port = ((System.Net.IPEndPoint)portProbe.LocalEndpoint).Port;
        portProbe.Stop();
        return port;
    }

    private static async Task CaptureAllOtlpRequestsAsync(HttpListener listener, System.Collections.Concurrent.ConcurrentQueue<CapturedOtlpRequest> captured, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                captured.Enqueue(await CaptureOtlpRequestAsync(listener, cancellationToken).ConfigureAwait(false));
            }
        }
        catch (OperationCanceledException)
        {
            // The test cancels the loop once it has what it needs.
        }
    }

    private static async Task<CapturedOtlpRequest> CaptureOtlpRequestAsync(HttpListener listener, CancellationToken cancellationToken)
    {
        var context = await listener.GetContextAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        using var body = new MemoryStream();
        await context.Request.InputStream.CopyToAsync(body, cancellationToken).ConfigureAwait(false);
        var captured = new CapturedOtlpRequest(context.Request.Url!.AbsolutePath, context.Request.ContentType, body.ToArray());
        context.Response.StatusCode = (int)HttpStatusCode.OK;
        context.Response.ContentLength64 = 0;
        context.Response.Close();
        return captured;
    }

    /// <summary>
    /// Throws if service resolution is attempted; used to prove pre-cancellation is handled first.
    /// </summary>
    private sealed class ThrowOnResolveServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => throw new InvalidOperationException("A pre-canceled check must not resolve services.");
    }

    /// <summary>
    /// Runs the framework health check over a container holding the given elements.
    /// </summary>
    private static async Task<HealthCheckResult> CheckAsync(IEnumerable<IModule> modules, IEnumerable<IPlugin> plugins)
    {
        var services = new ServiceCollection();
        foreach (var module in modules)
        {
            services.AddSingleton(module);
        }

        foreach (var plugin in plugins)
        {
            services.AddSingleton(plugin);
        }

        using var provider = services.BuildServiceProvider();
        var context = new TestApplicationContext(provider);
        var check = new LightFrameHealthCheck(context);
        var registration = new HealthCheckRegistration(
            LightFrameObservabilityExtensions.HealthCheckName,
            check,
            HealthStatus.Unhealthy,
            tags: null);

        return await check.CheckHealthAsync(new HealthCheckContext { Registration = registration }).ConfigureAwait(false);
    }

    /// <summary>
    /// Collects the display names of the spans it is handed.
    /// </summary>
    private sealed class CollectingProcessor(List<string> sink) : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity data) => sink.Add(data.DisplayName);
    }

    /// <summary>
    /// A module whose loaded state is chosen by the test. The constructor parameters are optional
    /// for the same reason the shared fixtures' are: the assembly scan registers every
    /// <see cref="IModule"/> in this assembly, so the type must stay activatable by the container.
    /// </summary>
    private sealed class FakeModule(string name = "FakeModule", bool isLoaded = true) : IModule
    {
        public OptionSet CommandLineOptions { get; } = new();

        public ComponentType ComponentType => ComponentType.Module;

        public IElementConfig ElementConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

        public string? Icon => null;

        public string Name { get; } = name;

        public bool IsLoaded { get; } = isLoaded;

        public Task InitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    /// <summary>
    /// A plugin whose enabled state is chosen by the test. Optional parameters for the same reason
    /// as <see cref="FakeModule"/>: the assembly scan registers every <see cref="IPlugin"/>.
    /// </summary>
    private sealed class FakePlugin(string name = "FakePlugin", bool isEnabled = true) : IPlugin
    {
        public ComponentType ComponentType => ComponentType.Plugin;

        public IElementConfig ElementConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

        public string? Icon => null;

        public string Name { get; } = name;

        public bool IsEnabled { get; } = isEnabled;

        public bool CanDisable() => true;

        public bool CanEnable() => true;

        public Task InitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> DisableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<bool> EnableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

        public void ConfigureServices(IServiceCollection services)
        {
        }

        public void SetServiceProvider(IServiceProvider serviceProvider)
        {
        }
    }
}
