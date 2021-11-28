// -------------------------------------------------------------------------------
// <copyright file="GenericSelfHostService`2.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using System;
    using System.IO;
    using System.Net;
    using Lamar;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.Extensions.DependencyInjection;
    using Xpleria.App.AspNetCore.Config;
    using Xpleria.App.AspNetCore.DependencyInjection;
    using Xpleria.App.AspNetCore.Hosting;
    using Xpleria.App.Config;
    using Xpleria.App.Service;

    /// <summary>
    /// A service class for the application with default settings.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    /// <typeparam name="TSelfHostDevConfig">The type of application dev config.</typeparam>
    public class GenericSelfHostService<TApplication, TSelfHostDevConfig> : GenericService<TApplication>, IService<TApplication>, IDisposable
        where TApplication : class, ISelfHostApplication, IApplicationContext
        where TSelfHostDevConfig : SelfHostDevConfig, new()
    {
        private TSelfHostDevConfig? devConfig;
        private IWebHost? host;

        /// <summary>
        /// The method that configures the web host.
        /// </summary>
        /// <param name="app">The application builder object that is used to configure the application's request pipeline.</param>
        protected virtual void Configure(IApplicationBuilder app)
        {
            if (app is null)
            {
                throw new ArgumentNullException(nameof(app));
            }

            var application = app.ApplicationServices.GetService<TApplication>();
            application?.ConfigureApp(app);
            application?.Init();
        }

        /// <summary>
        /// Configures the IoC container of the application.
        /// </summary>
        /// <param name="services">The service registry object.</param>
        protected virtual void ConfigureContainer(ServiceRegistry services)
        {
            DefaultAspNetCoreConfiguration.ConfigureAspNetCoreServices(services);
            this.ConfigureBaseServices(services);
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                this.host?.Dispose();
            }
        }

        /// <inheritdoc/>
        protected override IContainer? InitApplication(IApplicationStartupConfig applicationStartupConfig)
        {
            var fileName = $@"{Constants.ConfigFolder}\{Constants.ApplicationDevConfigFileName}";
            try
            {
                this.devConfig = JsonConfig.GetJsonConfig<TSelfHostDevConfig>(fileName);
            }
            catch (Exception e)
            {
                this.Logger.Error("Loading config failed due to an exception.");
                this.Logger.Error(e.Message);
                this.Logger.Error("Press any key to exit...");
                Console.ReadKey();
                throw;
            }

            if (this.devConfig.IpAddress is null || this.devConfig.Port == 0)
            {
                this.Logger.Error($"Configure the IP Address and Port for the Self Host Application in {Path.Combine(Constants.ConfigFolder, Constants.ApplicationDevConfigFileName)}");
                return null;
            }

            if (!IPAddress.TryParse(this.devConfig.IpAddress, out var _))
            {
                this.Logger.Error($"Could not parse IP Address: {this.devConfig.IpAddress}");
                return null;
            }

            if (this.devConfig.Port is < 1 or > 65535)
            {
                this.Logger.Error($"Invalid Port Number: {this.devConfig.Port}");
                return null;
            }

            var url = "http://" + this.devConfig.IpAddress + ":" + this.devConfig.Port;

            this.host = SelfHost.RunAsync(new Uri(url), applicationStartupConfig, this.ConfigureContainer, this.Configure);
            this.Application = this.host.Services.GetService<TApplication>();
            return this.host.Services.GetService<IContainer>();
        }
    }
}
