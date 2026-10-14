// -------------------------------------------------------------------------------
// <copyright file="DefaultWebConfiguration.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.DependencyInjection;

using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Serialization;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Web.SignalR;

/// <summary>
/// A class that contains methods for default configurations.
/// </summary>
public static class DefaultWebConfiguration
{
    /// <summary>
    /// Adds SignalR and MVC, when using a Web Host.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <param name="assembly">The assembly to be added in case of embbeded resources for MVC.</param>
    /// <param name="enableDebugging">Whether to enable debugging for SignalR.</param>
    public static void ConfigureWebServices(IServiceCollection services, Assembly? assembly = null, bool enableDebugging = false)
    {
        services.AddSignalR(hubOptions => hubOptions.EnableDetailedErrors = enableDebugging).AddJsonProtocol(options =>
        {
            // The pre-P5 Newtonsoft contract, reproduced on System.Text.Json (the SignalR
            // default): camelCase properties, named enums, ignore-null. STJ writes ISO-8601
            // date-times; Newtonsoft's DateTimeZoneHandling.Utc has no direct equivalent — the
            // kind normalization is handled on read by the serializer defaults.
            options.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.PayloadSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        });

        // The settings-change bridge (Level 7, "hubs as a monitoring surface"): composed here
        // because this is where SignalR — and therefore IHubContext<SettingsHub> — is registered.
        // It is a hosted service because the settings types are runtime types and the hub context
        // only resolves once the container is built.
        services.AddHostedService<SettingsChangeBroadcaster>();

        var mvcBuilder = services.AddControllersWithViews();
        if (assembly != null)
        {
            mvcBuilder.AddApplicationPart(assembly);
        }
    }

    /// <summary>
    /// Adds logging.
    /// </summary>
    /// <param name="services">The service registry.</param>
    public static void AddLogging(IServiceCollection services) => DefaultConfiguration.AddLogging(services);
}