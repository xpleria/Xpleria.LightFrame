// -------------------------------------------------------------------------------
// <copyright file="DefaultWebConfiguration.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.DependencyInjection;

using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Converters;
using Xpleria.LightFrame.DependencyInjection;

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
        services.AddSignalR(hubOptions => hubOptions.EnableDetailedErrors = enableDebugging).AddNewtonsoftJsonProtocol(options =>
        {
            options.PayloadSerializerSettings.Converters.Add(new StringEnumConverter());
            options.PayloadSerializerSettings.NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore;
            options.PayloadSerializerSettings.DateTimeZoneHandling = Newtonsoft.Json.DateTimeZoneHandling.Utc;
        });

        var mvcBuilder = services.AddControllersWithViews();
        if (assembly != null)
        {
            mvcBuilder.AddApplicationPart(assembly);
        }
    }

    /// <summary>
    /// Adds NLog logging.
    /// </summary>
    /// <param name="services">The service registry.</param>
    public static void AddLogging(IServiceCollection services) => DefaultConfiguration.AddLogging(services);
}