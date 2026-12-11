// -------------------------------------------------------------------------------
// <copyright file="SettingsChangeBroadcaster.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.SignalR;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Web.SignalR.Hubs;

/// <summary>
/// Makes the browser follow configuration changes: subscribes to the options monitor of every
/// registered component config's settings type and broadcasts a <see cref="ClientMethod"/> message
/// to every connected client when one of them changes on disk.
/// </summary>
/// <remarks>
/// <para>
/// A hosted service, because that is the only seam after the container is built — the settings
/// types are runtime types and <see cref="IHubContext{THub}"/> only resolves once SignalR is
/// composed. <see cref="IOptionsMonitor{TOptions}.OnChange"/> is the change signal: the component
/// config binder adds each settings file with <c>reloadOnChange</c> when the descriptor asks for it,
/// so a write from the settings hub or an external edit both surface here.
/// </para>
/// <para>
/// The wire contract, for the (future) TypeScript client: method <c>SettingsChanged</c>, two
/// arguments — the fully qualified name of the settings type (the same key
/// <c>SettingsHub.GetSchemaList()</c> uses) and the new settings object, serialized by the hub
/// protocol's <c>System.Text.Json</c> options (camelCase, named enums, ignore-null). The connect-time
/// snapshot keeps the <c>SettingsUpdated</c> method name and the store payload it always had; a
/// change notification deliberately does not reuse it, because the two carry different shapes.
/// </para>
/// </remarks>
public sealed class SettingsChangeBroadcaster : IHostedService, IDisposable
{
    /// <summary>
    /// The client method a settings change is broadcast on.
    /// </summary>
    public const string ClientMethod = "SettingsChanged";

    // The settings type is a runtime type, so the subscription has to close a generic method by
    // reflection; the target is this type's own private helper, not a foreign assembly.
#pragma warning disable S3011 // Reflection should not be used to increase accessibility of classes, methods, or fields
    private static readonly MethodInfo SubscribeMethod = typeof(SettingsChangeBroadcaster)
        .GetMethod(nameof(SubscribeCore), BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException($"{nameof(SubscribeCore)} is missing.");
#pragma warning restore S3011

    private readonly IServiceProvider serviceProvider;
    private readonly ILogger<SettingsChangeBroadcaster> logger;
    private readonly List<IDisposable> subscriptions = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsChangeBroadcaster"/> class.
    /// </summary>
    /// <param name="serviceProvider">The application's root service provider.</param>
    /// <param name="logger">The logging service.</param>
    public SettingsChangeBroadcaster(IServiceProvider serviceProvider, ILogger<SettingsChangeBroadcaster> logger)
    {
        this.serviceProvider = serviceProvider;
        this.logger = logger;
    }

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // SignalR is composed by ConfigureWebServices, which also registers this service; the null
        // check keeps a container that replaced SignalR from failing at startup.
        var hub = this.serviceProvider.GetService<IHubContext<SettingsHub>>();
        if (hub is null)
        {
            this.logger.LogDebug("SignalR is not composed: no settings changes will be broadcast.");
            return Task.CompletedTask;
        }

        // Distinct: several component configs may share one settings type (one per section).
        var appProvider = this.serviceProvider.GetService<IApplicationContext>()?.ServiceProvider ?? this.serviceProvider;
        var settingsTypes = appProvider.GetServices<IComponentConfig>()
            .Select(static config => config.SettingsType)
            .Distinct()
            .ToList();

        foreach (var settingsType in settingsTypes)
        {
            if (!settingsType.IsClass)
            {
                this.logger.LogWarning("Component config settings type '{SettingsType}' is not a class and cannot be monitored.", settingsType.FullName);
                continue;
            }

            var key = settingsType.FullName ?? settingsType.Name;
            try
            {
                if (SubscribeMethod.MakeGenericMethod(settingsType).Invoke(null, [appProvider, hub, key]) is IDisposable subscription)
                {
                    this.subscriptions.Add(subscription);
                }
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                // One settings type that cannot be monitored must not cost the others or startup.
                this.logger.LogWarning(e.InnerException, "Could not monitor settings type '{SettingsType}'; changes to it will not be broadcast.", key);
            }
        }

        this.logger.LogInformation("Following {SettingsTypeCount} settings type(s) for client updates.", this.subscriptions.Count);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        this.Dispose();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var subscription in this.subscriptions)
        {
            subscription.Dispose();
        }

        this.subscriptions.Clear();
    }

    /// <summary>
    /// Subscribes to one settings type's monitor. Invoked through reflection, because the settings
    /// type is only known at runtime.
    /// </summary>
    private static IDisposable? SubscribeCore<TSettings>(IServiceProvider serviceProvider, IHubContext<SettingsHub> hub, string key)
        where TSettings : class
    {
        var monitor = serviceProvider.GetRequiredService<IOptionsMonitor<TSettings>>();
        var broadcastLogger = serviceProvider.GetRequiredService<ILogger<SettingsChangeBroadcaster>>();

        // OnChange is the signal for both a settings-hub write and an external file edit. The
        // callback is synchronous, so the broadcast is started and its own failure handling lives
        // in BroadcastAsync: a client that has gone away must not surface anywhere but the log.
        return monitor.OnChange((settings, _) => Broadcast(hub, key, settings, broadcastLogger));
    }

    /// <summary>
    /// Starts one broadcast. Split out so the change callback stays a void call — assigning a
    /// <see cref="Task"/> inside <c>OnChange((settings, _) =&gt; ...)</c> binds the discard to the
    /// <see langword="string"/> parameter named <c>_</c> instead of discarding.
    /// </summary>
    private static void Broadcast<TSettings>(IHubContext<SettingsHub> hub, string key, TSettings settings, ILogger logger)
        => _ = BroadcastAsync(hub, key, settings, logger);

    private static async Task BroadcastAsync<TSettings>(IHubContext<SettingsHub> hub, string key, TSettings settings, ILogger logger)
    {
        try
        {
            await hub.Clients.All.SendAsync(ClientMethod, key, settings).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Broadcasting the change of settings '{SettingsKey}' failed.", key);
        }
    }
}
