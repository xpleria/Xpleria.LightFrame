// -------------------------------------------------------------------------------
// <copyright file="ServiceCollectionExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

using System;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Registration helpers for component configs.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers a component config as metadata. The config is registered as an <b>instance</b>
    /// so the compose pass can read it before the host is built; the binding to
    /// <c>IOptions&lt;TSettings&gt;</c> happens once, in the same compose pass, so scanned and
    /// manually registered configs bind identically.
    /// </summary>
    /// <typeparam name="TSettings">The strongly typed settings POCO.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="config">The component config instance.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddComponentConfig<TSettings>(this IServiceCollection services, IComponentConfig<TSettings> config)
        where TSettings : class, new()
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(config);

        services.AddSingleton(typeof(IComponentConfig), config);
        return services;
    }
}
