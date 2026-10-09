// -------------------------------------------------------------------------------
// <copyright file="TestComponent.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// Minimal <see cref="IComponent"/> for element-lifecycle tests.
/// </summary>
public sealed class TestComponent : IComponent
{
    /// <inheritdoc/>
    public ComponentType ComponentType => ComponentType.Component;

    /// <inheritdoc/>
    public IElementConfig ElementConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

    /// <inheritdoc/>
    public string? Icon => string.Empty;

    /// <inheritdoc/>
    public string Name => "TestComponent";

    /// <inheritdoc/>
    public Task InitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc/>
    public Task ShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <inheritdoc/>
    public void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public void SetServiceProvider(IServiceProvider serviceProvider)
    {
    }
}
