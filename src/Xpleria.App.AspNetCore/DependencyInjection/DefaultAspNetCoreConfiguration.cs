// -------------------------------------------------------------------------------
// <copyright file="DefaultAspNetCoreConfiguration.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.DependencyInjection
{
    using System.Reflection;
    using Lamar;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Newtonsoft.Json.Converters;
    using NLog.Web;

    /// <summary>
    /// A class that contains methods for default configurations.
    /// </summary>
    public static class DefaultAspNetCoreConfiguration
    {
        /// <summary>
        /// Adds SignalR and MVC, when using a Web Host.
        /// </summary>
        /// <param name="services">The service registry.</param>
        /// <param name="assembly">The assembly to be added in case of embbeded resources for MVC.</param>
        /// <param name="enableDebugging">Whether to enable debugging for SignalR.</param>
        public static void ConfigureAspNetCoreServices(ServiceRegistry services, Assembly? assembly = null, bool enableDebugging = false)
        {
#if NETSTANDARD2_0
            services.AddSignalR(hubOptions => hubOptions.EnableDetailedErrors = enableDebugging).AddNewtonsoftJsonProtocol(options =>
            {
                options.PayloadSerializerSettings.Converters.Add(new StringEnumConverter());
                options.PayloadSerializerSettings.DateTimeZoneHandling = Newtonsoft.Json.DateTimeZoneHandling.Utc;
                options.PayloadSerializerSettings.NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore;
            });
#endif
#if NETCOREAPP3_1 || NET6_0
            services.AddSignalR(hubOptions => hubOptions.EnableDetailedErrors = enableDebugging).AddNewtonsoftJsonProtocol(options =>
            {
                options.PayloadSerializerSettings.Converters.Add(new StringEnumConverter());
                options.PayloadSerializerSettings.NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore;
                options.PayloadSerializerSettings.DateTimeZoneHandling = Newtonsoft.Json.DateTimeZoneHandling.Utc;
            });
#endif

            var mvcBuilder = services.AddMvc();
            if (assembly != null)
            {
                mvcBuilder.AddApplicationPart(assembly);
            }
        }

        /// <summary>
        /// Adds NLog logging.
        /// </summary>
        /// <param name="services">The service registry.</param>
        public static void AddLogging(ServiceRegistry services)
        {
            services.AddLogging(logging =>
            {
                logging.AddFilter("*", LogLevel.Trace);
                logging.AddNLog(Constants.NLogConfigFile);
            });
        }
    }
}
