// -------------------------------------------------------------------------------
// <copyright file="TestApplicationContext.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// Minimal <see cref="IApplicationContext"/> for element-lifecycle tests. Members the tests do not
/// exercise return their empty default; the provider is whatever the test handed in.
/// </summary>
public sealed class TestApplicationContext(IServiceProvider serviceProvider, IDictionary<string, string>? userSettingsSchemas = null, IConfigStore? userSettingsStore = null) : IApplicationContext
{
    // Raised by no test path; implemented to satisfy the interface shape.
#pragma warning disable CS0067 // The event is never used
    /// <inheritdoc/>
    public event EventHandler<ConfigStoreUpdatedEventArgs>? DevConfigStoreUpdated;

    /// <inheritdoc/>
    public event EventHandler<ConfigStoreUpdatedEventArgs>? UserSettingsStoreUpdated;
#pragma warning restore CS0067

    /// <inheritdoc/>
    public CancellationToken CancellationToken => CancellationToken.None;

    /// <inheritdoc/>
    public string ConfigFolderPath => string.Empty;

    /// <inheritdoc/>
    public IConfigStore? DevConfigStore => null;

    /// <inheritdoc/>
    public HostingEnvironmentType HostingEnvironment => HostingEnvironmentType.Production;

    /// <inheritdoc/>
    public string Instance => "test";

    /// <inheritdoc/>
    public string InstanceFolderName => string.Empty;

    /// <inheritdoc/>
    public IServiceProvider ServiceProvider => serviceProvider;

    /// <inheritdoc/>
    public IConfigStore? UserSettingsStore => userSettingsStore;

    /// <inheritdoc/>
    public TConcreteType? GetModule<TConcreteType>()
        where TConcreteType : class, IModule => null;

    /// <inheritdoc/>
    public TConcreteType? GetPlugin<TConcreteType>()
        where TConcreteType : class, IPlugin => null;

    /// <inheritdoc/>
    public IDictionary<string, string> GetDevConfigSchemaList() => new Dictionary<string, string>(StringComparer.Ordinal);

    /// <inheritdoc/>
    public IDictionary<string, string> GetUserSettingsSchemaList() => userSettingsSchemas ?? new Dictionary<string, string>(StringComparer.Ordinal);

    /// <inheritdoc/>
    public Task NotifyAsync(string message, NotificationType notificationType) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task NotifyAsync(string message, NotificationType notificationType, int duration) => Task.CompletedTask;
}
