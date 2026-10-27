// -------------------------------------------------------------------------------
// <copyright file="SettingsBroadcastTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Tests.Fixtures;
using Xpleria.LightFrame.Web.DependencyInjection;
using Xpleria.LightFrame.Web.SignalR;
using Xpleria.LightFrame.Web.SignalR.Hubs;
using Xunit;

/// <summary>
/// Phase 6 Part B (B5): the settings-change bridge — a changed component-config section is
/// broadcast to connected clients, and stopping the host stops following it.
/// </summary>
public sealed class SettingsBroadcastTests
{
    /// <summary>
    /// The bridge is composed where SignalR is, so a web host gets it without asking.
    /// </summary>
    [Fact]
    public void ConfigureWebServices_RegistersTheSettingsChangeBroadcaster()
    {
        var services = new ServiceCollection();
        DefaultWebConfiguration.ConfigureWebServices(services);

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == typeof(SettingsChangeBroadcaster));
    }

    /// <summary>
    /// A configuration change of a registered component config's section reaches every client on the
    /// documented method, with the settings key the schema list uses and the new values.
    /// </summary>
    [Fact]
    public async Task AChangedSection_IsBroadcastToEveryClient_WithTheSettingsKey()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["ProbeSettings:Theme"] = "Dark",
            })
            .Build();

        var hub = new RecordingHubContext();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IComponentConfig>(new ProbeComponentConfig());
        services.Configure<ProbeSettings>(configuration.GetSection("ProbeSettings"));
        services.AddSingleton<IHubContext<SettingsHub>>(hub);
        services.AddHostedService<SettingsChangeBroadcaster>();

        using var provider = services.BuildServiceProvider();
        var broadcaster = Assert.Single(provider.GetServices<IHostedService>().OfType<SettingsChangeBroadcaster>());
        await broadcaster.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        configuration["ProbeSettings:Theme"] = "Light";
        configuration.Reload();

        var broadcast = await WaitForABroadcastAsync(hub).ConfigureAwait(true);

        Assert.Equal(SettingsChangeBroadcaster.ClientMethod, broadcast.Method);

        // The literal wire name, pinned: this is the contract the TypeScript client will implement.
        Assert.Equal("SettingsChanged", broadcast.Method);
        Assert.Equal(typeof(ProbeSettings).FullName, broadcast.Arguments[0]);

        var settings = Assert.IsType<ProbeSettings>(broadcast.Arguments[1]);
        Assert.Equal("Light", settings.Theme);
    }

    /// <summary>
    /// Stopping the host releases the subscriptions: a change after shutdown is not broadcast.
    /// </summary>
    [Fact]
    public async Task AfterTheHostStops_ChangesAreNoLongerBroadcast()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["ProbeSettings:Theme"] = "Dark",
            })
            .Build();

        var hub = new RecordingHubContext();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IComponentConfig>(new ProbeComponentConfig());
        services.Configure<ProbeSettings>(configuration.GetSection("ProbeSettings"));
        services.AddSingleton<IHubContext<SettingsHub>>(hub);
        services.AddHostedService<SettingsChangeBroadcaster>();

        using var provider = services.BuildServiceProvider();
        var broadcaster = Assert.Single(provider.GetServices<IHostedService>().OfType<SettingsChangeBroadcaster>());
        await broadcaster.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        await broadcaster.StopAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        configuration["ProbeSettings:Theme"] = "Light";
        configuration.Reload();
        await Task.Delay(250, TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Empty(hub.Sent);
    }

    /// <summary>
    /// Waits for the first broadcast, so the assertion does not depend on the change callback and
    /// the send completing synchronously.
    /// </summary>
    private static async Task<(string Method, object?[] Arguments)> WaitForABroadcastAsync(RecordingHubContext hub)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (hub.Sent.Count == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25).ConfigureAwait(false);
        }

        Assert.NotEmpty(hub.Sent);
        Assert.All(hub.Sent, sent => Assert.Equal(SettingsChangeBroadcaster.ClientMethod, sent.Method));
        return hub.Sent[^1];
    }

    /// <summary>
    /// Records what a hub context was asked to send, so the broadcast can be asserted without a
    /// connected client.
    /// </summary>
    private sealed class RecordingHubContext : IHubContext<SettingsHub>
    {
        public List<(string Method, object?[] Arguments)> Sent { get; } = [];

        public IHubClients Clients => new RecordingClients(this);

        public IGroupManager Groups => throw new NotSupportedException("Groups are not exercised by these tests.");

        private sealed class RecordingClients(RecordingHubContext owner) : IHubClients
        {
            public IClientProxy All => new RecordingClientProxy(owner);

            public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();

            public IClientProxy Client(string connectionId) => throw new NotSupportedException();

            public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();

            public IClientProxy Group(string groupName) => throw new NotSupportedException();

            public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();

            public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();

            public IClientProxy User(string userId) => throw new NotSupportedException();

            public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
        }

        private sealed class RecordingClientProxy(RecordingHubContext owner) : IClientProxy
        {
            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            {
                owner.Sent.Add((method, args));
                return Task.CompletedTask;
            }
        }
    }
}
