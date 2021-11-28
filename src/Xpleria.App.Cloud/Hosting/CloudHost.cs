// -------------------------------------------------------------------------------
// <copyright file="CloudHost.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Cloud.Hosting
{
    using System;
    using System.Threading;
    using Lamar;
    using Lamar.Microsoft.DependencyInjection;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using Xpleria.App;
    using Xpleria.App.Enums;
    using Xpleria.App.Service;

    /// <summary>
    /// A static class used to build and run an ASP .Net Core web host.
    /// </summary>
    public static class CloudHost
    {
        /// <summary>
        /// Runs the ASP .Net Core web host.
        /// </summary>
        /// <typeparam name="TStartup">The startup class to be used.</typeparam>
        /// <param name="hostingEnvironment">The type of hosting environment.</param>
        /// <returns>The web host object.</returns>
        public static IWebHost RunAsync<TStartup>(HostingEnvironmentType hostingEnvironment)
            where TStartup : class
        {
            var logger = NLog.LogManager.GetCurrentClassLogger();

            try
            {
                var webHostBuilder = new WebHostBuilder()
                    .UseLamar()
#if !NETSTANDARD2_0
                    .UseIIS()
#endif
                    .UseStartup<TStartup>()
                    .UseEnvironment(hostingEnvironment.ToString());

                var host = webHostBuilder.Build();
                host.RunAsync();
                return host;
            }
            catch (Exception e)
            {
                logger.Error(e.Message);
                throw;
            }
        }

        /// <summary>
        /// Runs the ASP .Net Core web host.
        /// </summary>
        /// <param name="hostingEnvironment">The hosting environment of the application.</param>
        /// <param name="configureServices">The action that configures the services.</param>
        /// <param name="configure">The action that configures the application.</param>
        /// <param name="cancellationToken">The cancellation tokenof the application.</param>
        /// <returns>The web host object.</returns>
        public static IWebHost RunAsync(HostingEnvironmentType hostingEnvironment, Action<ServiceRegistry> configureServices, Action<IApplicationBuilder> configure, CancellationToken cancellationToken)
        {
            var logger = NLog.LogManager.GetCurrentClassLogger();

            try
            {
                var webHostBuilder = new WebHostBuilder()
                    .UseLamar((context, services) => configureServices(services))
#if !NETSTANDARD2_0
                    .UseIIS()
#endif
                    .Configure(configure)
                    .UseEnvironment(hostingEnvironment.ToString());

                var host = webHostBuilder.Build();
                host.RunAsync(cancellationToken);
                return host;
            }
            catch (Exception e)
            {
                logger.Error(e.Message);
                throw;
            }
        }

        /// <summary>
        /// Runs the ASP .Net Core web host.
        /// </summary>
        /// <param name="applicationContext">The application context.</param>
        /// <param name="configureServices">The action that configures the services.</param>
        /// <param name="configure">The action that configures the application.</param>
        /// <returns>The web host object.</returns>
        public static IWebHost RunAsync(IApplicationContext applicationContext, Action<ServiceRegistry> configureServices, Action<IApplicationBuilder> configure)
        {
            if (applicationContext is null)
            {
                throw new ArgumentNullException(nameof(applicationContext));
            }

            return RunAsync(applicationContext.HostingEnvironment, configureServices, configure, applicationContext.CancellationToken);
        }

        /// <summary>
        /// Runs the ASP .Net Core web host.
        /// </summary>
        /// <param name="applicationStartupConfig">The startup config of the application.</param>
        /// <param name="configureServices">The action that configures the services.</param>
        /// <param name="configure">The action that configures the application.</param>
        /// <returns>The web host object.</returns>
        public static IWebHost RunAsync(IApplicationStartupConfig applicationStartupConfig, Action<ServiceRegistry> configureServices, Action<IApplicationBuilder> configure)
        {
            if (applicationStartupConfig is null)
            {
                throw new ArgumentNullException(nameof(applicationStartupConfig));
            }

            return RunAsync(applicationStartupConfig.HostingEnvironment, configureServices, configure, applicationStartupConfig.CancellationToken);
        }
    }
}
