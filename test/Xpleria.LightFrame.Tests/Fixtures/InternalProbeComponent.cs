// -------------------------------------------------------------------------------
// <copyright file="InternalProbeComponent.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Enums;

/// <summary>
/// A deliberately <b>internal</b> probe component: assembly scanning has always registered
/// non-public element types (the scan filtered only on <c>IsClass</c>/<c>IsAbstract</c>), and the
/// Scrutor-based scan must keep that behaviour (<c>publicOnly: false</c>), not silently switch to
/// the library's public-only default.
/// </summary>
internal sealed class InternalProbeComponent : BaseFirstClassElement, IComponent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="InternalProbeComponent"/> class.
    /// </summary>
    public InternalProbeComponent()
        : base(nameof(InternalProbeComponent), ComponentType.Component)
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
