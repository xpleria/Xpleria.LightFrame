// -------------------------------------------------------------------------------
// <copyright file="ServiceCollectionExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.DependencyInjection;

using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for registering the application with a service collection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the application type with its <see cref="IApplication"/> and
    /// <see cref="IApplicationContext"/> service surfaces.
    /// </summary>
    /// <typeparam name="TApplication">The type of the application.</typeparam>
    /// <param name="services">The service registry.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection ConfigureApplication<TApplication>(this IServiceCollection services)
        where TApplication : class, IApplication, IApplicationContext
    {
        services.AddSingleton<TApplication>();
        services.AddSingleton<IApplication>(x => x.GetRequiredService<TApplication>());
        services.AddSingleton<IApplicationContext>(x => x.GetRequiredService<TApplication>());
        return services;
    }
}
