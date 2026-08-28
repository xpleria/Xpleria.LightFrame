// -------------------------------------------------------------------------------
// <copyright file="IComponent.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The base interface for a module feature component.
/// </summary>
public interface IComponent : IFirstClassElement
{
    /// <summary>
    /// Configures the service collection of the module to which the plugin belongs
    /// by injecting dependencies implemented by the plugin.
    /// </summary>
    /// <param name="services">The service registry of the service collection.</param>
    /// <remarks>
    /// This intentionally has no async counterpart: registering services with an
    /// <see cref="IServiceCollection"/> is in-memory descriptor bookkeeping, never I/O, and
    /// ASP.NET Core's own <c>ConfigureServices</c> convention that this mirrors is sync-only too.
    /// </remarks>
    void ConfigureServices(IServiceCollection services);

    /// <summary>
    /// Sets the service provider used by the component.
    /// </summary>
    /// <param name="serviceProvider">The service provider of the module to which the component belongs.</param>
    void SetServiceProvider(IServiceProvider serviceProvider);
}
