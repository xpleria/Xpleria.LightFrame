// -------------------------------------------------------------------------------
// <copyright file="ProductionWebCompositionTests.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Builder;
using AspNetWebApplication = Microsoft.AspNetCore.Builder.WebApplication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Tests.Fixtures;
using Xpleria.LightFrame.Web;
using Xpleria.LightFrame.Web.Diagnostics;
using Xpleria.LightFrame.Web.Settings;

/// <summary>
/// Exercises the production web-module composition path through a real TestServer pipeline.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class ProductionWebCompositionTests
{
    private const string PluginBasePath = "/module/plugins/probe";

    /// <summary>
    /// The built web pipeline serves plugin assets, MVC routes and SPA fallback, negotiates and
    /// connects a SignalR hub, and applies the live owner gate to each path.
    /// </summary>
    [Fact]
    public async Task ConfigureAppInternal_ComposesPluginAssetsRoutesFallbackAndSignalR()
    {
        var module = new TestWebModule();
        var plugin = new TestWebPlugin();
        plugin.WebSettings.WebPath = PluginBasePath;
        plugin.WebSettings.WebRootAssembly = typeof(ProductionWebCompositionTests).Assembly;
        plugin.WebSettings.WebRootNamespace = "Xpleria.LightFrame.Tests.WebRoot";
        plugin.WebSettings.AddMvcRouteMapping("probe-route", "ProductionWebPluginRoute", "Index", "route");
        plugin.WebSettings.AddSignalRMapping<ProbeHub>("realtime");
        module.AddPluginForTest(plugin);

        using var webActivityListener = new ActivityListener
        {
            ShouldListenTo = source => string.Equals(source.Name, "Xpleria.LightFrame.Web", StringComparison.Ordinal),
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(webActivityListener);
        Assert.True(LightFrameWebDiagnostics.Web.HasListeners());

        var pipelineMeasurements = new ConcurrentQueue<string>();
        using var meterListener = new MeterListener
        {
            InstrumentPublished = static (instrument, listener) =>
            {
                if (string.Equals(instrument.Meter.Name, "Xpleria.LightFrame.Web", StringComparison.Ordinal))
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, _, _, _) => pipelineMeasurements.Enqueue(instrument.Name));
        meterListener.Start();

        var builder = AspNetWebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        module.ConfigureServicesForTest(builder.Services);
        using var app = builder.Build();
        module.ConfigureAppForTest(app);

        Assert.Equal("web.pipeline.configure", module.ConfigureActivity?.DisplayName);
        Assert.Equal(module.Name, module.ConfigureActivity?.GetTagItem("lf.module.name"));
        Assert.Contains(pipelineMeasurements, instrument => string.Equals(instrument, LightFrameWebDiagnostics.PipelinesConfiguredInstrument, StringComparison.Ordinal));

        var cancellationToken = TestContext.Current.CancellationToken;
        await app.StartAsync(cancellationToken);
        var client = app.GetTestClient();
        await AssertEnabledWebPipelineAsync(client, app.GetTestServer(), cancellationToken);

        await plugin.DisableAsync(cancellationToken);
        await AssertDisabledWebPipelineAsync(client, cancellationToken);

        await plugin.EnableAsync(cancellationToken);
        using var reenabledAssetResponse = await client.GetAsync($"{PluginBasePath}/index.html", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, reenabledAssetResponse.StatusCode);
    }

    private static async Task AssertEnabledWebPipelineAsync(HttpClient client, TestServer testServer, CancellationToken cancellationToken)
    {
        using var assetResponse = await client.GetAsync($"{PluginBasePath}/index.html", cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, assetResponse.StatusCode);
        Assert.Contains("lf-spa-index-fixture", await assetResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

        using var pluginSpaResponse = await client.GetAsync(PluginBasePath, cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, pluginSpaResponse.StatusCode);
        Assert.Contains("lf-spa-index-fixture", await pluginSpaResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

        using var routeResponse = await client.GetAsync($"{PluginBasePath}/route", cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, routeResponse.StatusCode);
        Assert.Equal("plugin-route-fixture", await routeResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

        using var fallbackResponse = await client.GetAsync($"{PluginBasePath}/nested/client-route", cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, fallbackResponse.StatusCode);
        Assert.Contains("lf-spa-index-fixture", await fallbackResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

        var hubPath = $"{PluginBasePath}/realtime";
        using var negotiateResponse = await client.PostAsync($"{hubPath}/negotiate?negotiateVersion=1", content: null, cancellationToken: cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, negotiateResponse.StatusCode);
        using var negotiateDocument = JsonDocument.Parse(await negotiateResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
        var connectionToken = negotiateDocument.RootElement.GetProperty("connectionToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(connectionToken));

        var webSocketClient = testServer.CreateWebSocketClient();
        using var handshakeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        handshakeTimeout.CancelAfter(TimeSpan.FromSeconds(5));
        using var socket = await webSocketClient.ConnectAsync(
            new Uri($"ws://localhost{hubPath}?id={Uri.EscapeDataString(connectionToken)}"),
            handshakeTimeout.Token).ConfigureAwait(false);
        var handshake = Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e");
        await socket.SendAsync(new ArraySegment<byte>(handshake), WebSocketMessageType.Text, endOfMessage: true, cancellationToken: handshakeTimeout.Token).ConfigureAwait(false);
        var responseBuffer = new byte[256];
        var handshakeResponse = await socket.ReceiveAsync(new ArraySegment<byte>(responseBuffer), handshakeTimeout.Token).ConfigureAwait(false);
        Assert.Equal(WebSocketMessageType.Text, handshakeResponse.MessageType);
        Assert.Equal("{}\u001e", Encoding.UTF8.GetString(responseBuffer, 0, handshakeResponse.Count));
        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "test complete", handshakeTimeout.Token).ConfigureAwait(false);
    }

    private static async Task AssertDisabledWebPipelineAsync(HttpClient client, CancellationToken cancellationToken)
    {
        using var assetResponse = await client.GetAsync($"{PluginBasePath}/index.html", cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.NotFound, assetResponse.StatusCode);
        using var routeResponse = await client.GetAsync($"{PluginBasePath}/route", cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.NotFound, routeResponse.StatusCode);
        using var spaResponse = await client.GetAsync(PluginBasePath, cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.NotFound, spaResponse.StatusCode);
        using var fallbackResponse = await client.GetAsync($"{PluginBasePath}/nested/client-route", cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.NotFound, fallbackResponse.StatusCode);
        using var negotiateResponse = await client.PostAsync($"{PluginBasePath}/realtime/negotiate?negotiateVersion=1", content: null, cancellationToken: cancellationToken).ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.NotFound, negotiateResponse.StatusCode);
    }

    private static IServiceProvider CreateApplicationServices()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IApplicationContext>(provider => new TestApplicationContext(provider));
        return services.BuildServiceProvider();
    }

    private static readonly IServiceProvider ApplicationServices = CreateApplicationServices();

    /// <summary>
    /// A test module that exposes the protected production composition hooks without replacing them.
    /// Its parameterless constructor keeps the test-assembly scanner able to construct the module.
    /// </summary>
    private sealed class TestWebModule : WebModule<IComponent, IPlugin>
    {
        public TestWebModule()
            : base("IntegrationModule", "/module", ApplicationServices, NullLogger<WebModule<IComponent, IPlugin>>.Instance)
        {
            this.WebSettings.WebRootAssembly = typeof(ProductionWebCompositionTests).Assembly;
            this.WebSettings.WebRootNamespace = "Xpleria.LightFrame.Tests.WebRoot";
        }

        public void AddPluginForTest(IPlugin plugin) => this.SetUpPlugin(plugin);

        public void ConfigureServicesForTest(IServiceCollection services) => this.ConfigureServicesInternal(services);

        public void ConfigureAppForTest(AspNetWebApplication app) => this.ConfigureAppInternal(app);

        public Activity? ConfigureActivity { get; private set; }

        protected override void Configure(IApplicationBuilder app) => this.ConfigureActivity = Activity.Current;
    }

    /// <summary>
    /// A minimal web plugin configured with a real MVC route, SignalR hub and embedded SPA root.
    /// </summary>
    private sealed class TestWebPlugin : IWebPlugin
    {
        public TestWebPlugin()
        {
        }

        public Xpleria.LightFrame.Enums.ComponentType ComponentType => Xpleria.LightFrame.Enums.ComponentType.Plugin;

        public IElementConfig ElementConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

        public string? Icon => null;

        public bool IsEnabled { get; private set; } = true;

        public string Name => "ProductionWebPlugin";

        public IPluginWebSettings WebSettings { get; } = new PluginWebSettings();

        public bool CanDisable() => true;

        public bool CanEnable() => true;

        public void ConfigureServices(IServiceCollection services)
        {
        }

        public Task<bool> DisableAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            this.IsEnabled = false;
            return Task.FromResult(true);
        }

        public Task<bool> EnableAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            this.IsEnabled = true;
            return Task.FromResult(true);
        }

        public Task InitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void SetServiceProvider(IServiceProvider serviceProvider)
        {
        }
    }

    /// <summary>
    /// A minimal SignalR hub used by the production pipeline connect handshake.
    /// </summary>
    public sealed class ProbeHub : Hub
    {
    }
}
