// -------------------------------------------------------------------------------
// <copyright file="ProbePlugin.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Enums;

/// <summary>
/// A probe plugin. See <see cref="ProbeModule"/> for why these types exist.
/// </summary>
public sealed class ProbePlugin : BaseElement, IPlugin
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProbePlugin"/> class.
    /// </summary>
    public ProbePlugin()
        : base(nameof(ProbePlugin), ComponentType.Plugin)
    {
    }

    /// <inheritdoc/>
    public bool IsEnabled => true;

    /// <inheritdoc/>
    public void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public bool CanDisable() => true;

    /// <inheritdoc/>
    public bool CanEnable() => true;

    /// <inheritdoc/>
    public Task<bool> DisableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    /// <inheritdoc/>
    public Task<bool> EnableAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    /// <inheritdoc/>
    public void SetServiceProvider(IServiceProvider serviceProvider)
    {
    }
}
