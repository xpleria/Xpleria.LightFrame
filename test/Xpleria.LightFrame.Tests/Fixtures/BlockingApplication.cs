// -------------------------------------------------------------------------------
// <copyright file="BlockingApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Threading;
using System.Threading.Tasks;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// An <see cref="IApplication"/> whose initialization blocks until released — the shape of a
/// module whose init awaits the web server. Used by the readiness-gate (deadlock) test.
/// </summary>
public sealed class BlockingApplication : IApplication
{
    private readonly TaskCompletionSource releaseGate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Gets a value indicating whether <see cref="InitAsync"/> was entered.
    /// </summary>
    public bool InitStarted { get; private set; }

    /// <summary>
    /// Gets a value indicating whether <see cref="ShutdownAsync"/> was entered.
    /// </summary>
    public bool ShutdownCalled { get; private set; }

    /// <summary>
    /// Releases the blocked initialization.
    /// </summary>
    public void ReleaseInit() => this.releaseGate.TrySetResult();

    /// <inheritdoc/>
    public ComponentType ComponentType => ComponentType.Application;

    /// <inheritdoc/>
    public IElementConfig ElementConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

    /// <inheritdoc/>
    public string? Icon => string.Empty;

    /// <inheritdoc/>
    public string Name => "BlockingApplication";

    /// <inheritdoc/>
    public Task InitAsync(CancellationToken cancellationToken = default)
    {
        this.InitStarted = true;
        return this.releaseGate.Task;
    }

    /// <inheritdoc/>
    public Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
        this.ShutdownCalled = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task WaitForInitializationAsync(CancellationToken cancellationToken = default) => this.releaseGate.Task;
}
