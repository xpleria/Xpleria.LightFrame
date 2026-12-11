// -------------------------------------------------------------------------------
// <copyright file="TestPlugin.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// Minimal <see cref="IPlugin"/> for element-lifecycle tests.
/// </summary>
public sealed class TestPlugin : IPlugin
{
    /// <inheritdoc/>
    public ComponentType ComponentType => ComponentType.Plugin;

    /// <inheritdoc/>
    public IElementConfig ElementConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

    /// <inheritdoc/>
    public string? Icon => string.Empty;

    /// <inheritdoc/>
    public string Name => "TestPlugin";

    /// <inheritdoc/>
    public bool IsEnabled => true;

    /// <inheritdoc/>
    public bool CanDisable() => true;

    /// <inheritdoc/>
    public bool CanEnable() => true;

    /// <inheritdoc/>
    public Task InitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<bool> DisableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    /// <inheritdoc/>
    public Task<bool> EnableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    /// <inheritdoc/>
    public void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public void SetServiceProvider(IServiceProvider serviceProvider)
    {
    }
}
