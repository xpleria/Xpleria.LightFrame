// -------------------------------------------------------------------------------
// <copyright file="ProbeComponent.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Enums;

/// <summary>
/// A probe component. See <see cref="ProbeModule"/> for why these types exist.
/// </summary>
public sealed class ProbeComponent : BaseFirstClassElement, IComponent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProbeComponent"/> class.
    /// </summary>
    public ProbeComponent()
        : base(nameof(ProbeComponent), ComponentType.Component)
    {
    }

    /// <inheritdoc/>
    public void ConfigureServices(IServiceCollection services)
    {
    }

    /// <inheritdoc/>
    public void SetServiceProvider(IServiceProvider serviceProvider)
    {
    }
}
