// -------------------------------------------------------------------------------
// <copyright file="NewtonsoftJsonServiceCollectionExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.DependencyInjection;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xpleria.LightFrame.Config;

/// <summary>
/// Registers the legacy Newtonsoft.Json configuration model with a LightFrame application.
/// </summary>
public static class NewtonsoftJsonServiceCollectionExtensions
{
    /// <summary>
    /// Enables the legacy <c>dev-config.json</c> / <c>user-settings.json</c> stores, which
    /// back every element whose <see cref="IElementConfig"/> declares a <see cref="JsonConfig"/>
    /// (typically through <see cref="ComponentConfig{TDevConfig, TUserSettings}"/>). Without
    /// this registration such an application fails at start-up with a message naming the
    /// elements that need it. Idempotent.
    /// </summary>
    /// <param name="services">The application's service collection.</param>
    /// <returns>The same service collection, for chaining.</returns>
    public static IServiceCollection AddLightFrameNewtonsoftJson(this IServiceCollection services)
    {
        services.TryAddSingleton<IConfigStoreSerializer, NewtonsoftConfigStoreSerializer>();
        return services;
    }
}
