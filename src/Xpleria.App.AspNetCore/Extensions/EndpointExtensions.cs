// -------------------------------------------------------------------------------
// <copyright file="EndpointExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Extensions
{
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Routing;
    using Xpleria.App.AspNetCore.SignalR.Hubs;
    using Xpleria.App.Extensions;

#if NETCOREAPP3_1 || NET6_0
    /// <summary>
    /// An extension class for the ASP .Net Core <see cref="IEndpointRouteBuilder"/>.
    /// </summary>
#endif
#if NETSTANDARD2_0
    /// <summary>
    /// An extension class for ASP .Net Core routes.
    /// </summary>
#endif
    public static class EndpointExtensions
    {
#if NETCOREAPP3_1 || NET6_0
        /// <summary>
        /// Adds the <see cref="LogHub"/>, <see cref="NotificationHub"/> and the <see cref="SettingsHub"/>
        /// as endpoints at: <code>/[base-href]/framework/[hub-name]-hub</code>
        /// </summary>
        /// <param name="endpoints">The <see cref="IEndpointRouteBuilder"/> to add the routes to.</param>
        /// <param name="baseHref">The base HREF to be prepended.</param>
        public static void AddFrameworkHubs(this IEndpointRouteBuilder endpoints, string baseHref = "")
        {
            endpoints.MapHub<LogHub>("framework/log-hub".GetAbsolutePath(baseHref));
            endpoints.MapHub<NotificationHub>("framework/notification-hub".GetAbsolutePath(baseHref));
            endpoints.MapHub<SettingsHub>("framework/settings-hub".GetAbsolutePath(baseHref));
        }
#endif
#if NETSTANDARD2_0
        /// <summary>
        /// Adds the <see cref="LogHub"/>, <see cref="NotificationHub"/> and the <see cref="SettingsHub"/>
        /// as endpoints at: <code>/[base-href]/framework/[hub-name]-hub</code>
        /// </summary>
        /// <param name="routes">The <see cref="HubRouteBuilder"/> to add the routes to.</param>
        /// <param name="baseHref">The base HREF to be prepended.</param>
        public static void AddFrameworkHubs(this HubRouteBuilder routes, string baseHref = "")
        {
            routes?.MapHub<LogHub>("framework/log-hub".GetAbsolutePath(baseHref));
            routes?.MapHub<NotificationHub>("framework/notification-hub".GetAbsolutePath(baseHref));
            routes?.MapHub<SettingsHub>("framework/settings-hub".GetAbsolutePath(baseHref));
        }
#endif
    }
}
