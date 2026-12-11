// -------------------------------------------------------------------------------
// <copyright file="WebPipelineTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.Web.Extensions;
using Xpleria.LightFrame.Web.DependencyInjection;
using Microsoft.AspNetCore.SignalR;
using Xpleria.LightFrame.Web.Hosting;
using Xpleria.LightFrame.Web.SignalR;
using Xunit;

/// <summary>
/// Phase 5 gate tests for the re-typed web pipeline (owner gating, SPA fallback, the SignalR
/// System.Text.Json contract, deterministic scan order), served through a real
/// <see cref="WebApplication"/> on a test server.
/// </summary>
public sealed class WebPipelineTests
{
    /// <summary>
    /// Tests the owner gate: a disabled owner's endpoint answers 404 while a sibling's serves, and
    /// re-enabling restores the endpoint — all without remapping the pipeline.
    /// </summary>
    [Fact]
    public async Task OwnerGate_DisabledOwner404s_SiblingServes_EnableRestores()
    {
        using var app = BuildGatedApp(out var registry);
        var alphaEnabled = true;
        registry.Add("Alpha", "/alpha", () => alphaEnabled);
        registry.Add("Beta", "/beta", () => true);

        // Mappings are static and must be applied BEFORE the host starts (a built WebApplication
        // cannot be re-mapped); availability stays dynamic through the live probes.
        app.MapGet("/alpha/x", () => "alpha").Add(eb => eb.Metadata.Add(new WebOwnerMetadata("Alpha")));
        app.MapGet("/beta/x", () => "beta").Add(eb => eb.Metadata.Add(new WebOwnerMetadata("Beta")));
        app.MapGet("/alphabet/asset.js", () => "unrelated");

        await app.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var client = app.GetTestClient();

        // Both up.
        Assert.Equal("alpha", await client.GetStringAsync("/alpha/x", TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal("beta", await client.GetStringAsync("/beta/x", TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal("unrelated", await client.GetStringAsync("/alphabet/asset.js", TestContext.Current.CancellationToken).ConfigureAwait(true));

        // Disable Alpha: its endpoints (and its base-href paths) 404; the sibling is unaffected.
        alphaEnabled = false;
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await client.GetAsync("/alpha/x", TestContext.Current.CancellationToken).ConfigureAwait(true)).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await client.GetAsync("/alpha/asset.js", TestContext.Current.CancellationToken).ConfigureAwait(true)).StatusCode);
        Assert.Equal("unrelated", await client.GetStringAsync("/alphabet/asset.js", TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal("beta", await client.GetStringAsync("/beta/x", TestContext.Current.CancellationToken).ConfigureAwait(true));

        // Re-enable: restored, no remap.
        alphaEnabled = true;
        Assert.Equal("alpha", await client.GetStringAsync("/alpha/x", TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    /// <summary>
    /// Tests that an unmatched request falls back to the embedded SPA index (the embedded
    /// <c>WebRoot</c> provider + <c>MapFallback</c> — the 6.2.C shape: <c>MapStaticAssets</c>
    /// cannot see these assets, so <c>UseStaticFiles</c> stays).
    /// </summary>
    [Fact]
    public async Task SpaFallback_ServesEmbeddedIndex()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddRouting();
        var app = builder.Build();
        app.UseRouting();
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new EmbeddedFileProvider(typeof(WebPipelineTests).Assembly, "Xpleria.LightFrame.Tests.WebRoot"),
            RequestPath = string.Empty,
        });
        app.MapFallback(async context => await context.ReturnIndexFile(typeof(WebPipelineTests).Assembly, "Xpleria.LightFrame.Tests.WebRoot").ConfigureAwait(false));
        await app.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        var client = app.GetTestClient();

        var body = await client.GetStringAsync("/some/spa/route", TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Contains("lf-spa-index-fixture", body, StringComparison.Ordinal);
    }

    /// <summary>
    /// Tests that the SignalR JSON protocol reproduces the pre-P5 Newtonsoft wire contract:
    /// camelCase properties, named enums, ignore-null.
    /// </summary>
    [Fact]
    public void ConfigureWebServices_SignalRJsonContract_MatchesTheNewtonsoftShape()
    {
        var services = new ServiceCollection();
        DefaultWebConfiguration.ConfigureWebServices(services);

        var provider = services.BuildServiceProvider();
        var payloadOptions = provider.GetRequiredService<IOptions<JsonHubProtocolOptions>>().Value.PayloadSerializerOptions;

        Assert.Equal(JsonNamingPolicy.CamelCase, payloadOptions.PropertyNamingPolicy);
        Assert.Equal(System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull, payloadOptions.DefaultIgnoreCondition);
        Assert.Contains(payloadOptions.Converters, static c => c is System.Text.Json.Serialization.JsonStringEnumConverter);

        // The observable payload: PascalCase .NET properties serialize camelCase; enums as names.
        var payload = System.Text.Json.JsonSerializer.Serialize(new SampleWirePayload { SampleEnum = SampleWireKind.Two, Extra = null }, payloadOptions);
        Assert.Contains("\"sampleEnum\":\"Two\"", payload, StringComparison.Ordinal);
        Assert.DoesNotContain("Extra", payload, StringComparison.Ordinal);
    }

    /// <summary>
    /// Tests that the module/plugin scan is deterministic: two module folders named so that
    /// filesystem enumeration order is unstable in principle produce registrations in sorted
    /// folder order.
    /// </summary>
    [Fact]
    public void AddModulesAndPlugins_ModuleFolders_RegisterInSortedOrder()
    {
        var root = Path.Combine(Path.GetTempPath(), "lf-webdet-" + Guid.NewGuid().ToString("N"));
        var source = typeof(WebPipelineTests).Assembly.Location;
        foreach (var name in new[] { "Zeta", "Alpha" })
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, name));
            File.Copy(source, Path.Combine(folder.FullName, "Xpleria.LightFrame.Tests." + name + ".dll"), overwrite: true);
        }

        try
        {
            var services = new ServiceCollection();
            var configuration = new Microsoft.Extensions.Configuration.ConfigurationManager
            {
                ["LightFrame:ModulesFolderPath"] = root,
            };
            DefaultConfiguration.AddModulesAndPlugins(services, DefaultAssemblySource.Instance, new LightFramePaths(configuration));

            // The base-directory scan registers the test assembly's own fixtures first; the two
            // module FOLDERS must register in sorted order (Alpha before Zeta) — each copied
            // assembly carries the same fixture type, so the folder decides the order.
            var fromFolders = services.Where(d => d.ServiceType == typeof(Xpleria.LightFrame.IModule))
                .Select(d => d.ImplementationType!.Assembly.Location)
                .Where(l => l.Contains("lf-webdet", StringComparison.OrdinalIgnoreCase))
                .ToList();
            Assert.Equal(2, fromFolders.Distinct(StringComparer.Ordinal).Count());
            var sep = Path.DirectorySeparatorChar;
            Assert.Contains($"{sep}Alpha{sep}", fromFolders[0], StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"{sep}Zeta{sep}", fromFolders[^1], StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A load context still holds a copied assembly file open; leak the tree.
            }
        }
    }

    /// <summary>
    /// Tests exact-base, descendant, sibling-prefix, and trailing-slash semantics for disabled-owner paths.
    /// </summary>
    [Fact]
    public void WebOwnerRegistry_PathMatchingUsesSegmentsAndNormalizesTrailingSlash()
    {
        var registry = new WebOwnerRegistry();
        registry.Add("Alpha", "/alpha/", () => false);

        Assert.True(registry.IsPathDisabled("/alpha"));
        Assert.True(registry.IsPathDisabled("/alpha/asset.js"));
        Assert.False(registry.IsPathDisabled("/alphabet/asset.js"));

        var rootRegistry = new WebOwnerRegistry();
        rootRegistry.Add("Root", "/", () => false);
        Assert.True(rootRegistry.IsPathDisabled("/any/path"));
    }

    /// <summary>
    /// Builds a gated pipeline on a test server.
    /// </summary>
    /// <returns>The built app, the owner registry and a test client for it.</returns>
    private static WebApplication BuildGatedApp(out WebOwnerRegistry registry)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddRouting();
        builder.Services.AddSingleton<WebOwnerRegistry>();
        var app = builder.Build();
        app.UseRouting();
        app.UseMiddleware<WebOwnerGateMiddleware>();
        registry = app.Services.GetRequiredService<WebOwnerRegistry>();
        return app;
    }

    private sealed class SampleWirePayload
    {
        public SampleWireKind SampleEnum { get; set; } = SampleWireKind.One;

        public string? Extra { get; set; }
    }

    private enum SampleWireKind
    {
        One,
        Two,
    }
}
