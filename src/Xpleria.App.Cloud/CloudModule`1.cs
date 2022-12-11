// -------------------------------------------------------------------------------
// <copyright file="CloudModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Cloud
{
    using System.Threading;
    using Lamar;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.AspNetCore.Server.Kestrel.Core;
    using Microsoft.Extensions.Logging;
    using Xpleria.App.AspNetCore;
    using Xpleria.App.Cloud.Hosting;

    /// <summary>
    /// The abstract class for an application module.
    /// </summary>
    /// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
    public abstract class CloudModule<TPlugin> : BaseAspNetCoreModule<TPlugin>, ICloudModule
        where TPlugin : IPlugin
    {
        private readonly ManualResetEvent webHostStartedEvent = new(false);

        /// <summary>
        /// Initializes a new instance of the <see cref="CloudModule{TPluginType}"/> class.
        /// </summary>
        /// <param name="moduleName">The name of the module.</param>
        /// <param name="logger">The logging service.</param>
        /// <param name="applicationContainer">The application's IoC Container.</param>
        public CloudModule(string moduleName, IContainer applicationContainer, ILogger<CloudModule<TPlugin>> logger)
            : base(moduleName, applicationContainer, logger)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="CloudModule{TPluginType}"/> class.
        /// </summary>
        /// <param name="moduleName">The name of the module.</param>
        /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
        /// <param name="logger">The logging service.</param>
        /// <param name="applicationContainer">The application's IoC Container.</param>
        public CloudModule(string moduleName, string moduleWebPath, IContainer applicationContainer, ILogger<CloudModule<TPlugin>> logger)
            : base(moduleName, moduleWebPath, applicationContainer, logger)
        {
            this.ApplicationContext.CancellationToken.Register(() => this.webHostStartedEvent.Set());
        }

        /// <summary>
        /// Gets the ASP .Net Core host object.
        /// </summary>
        protected IWebHost? Host { get; private set; }

        /// <inheritdoc/>
        public void ConfigureApp(IApplicationBuilder app)
        {
            this.ConfigureAppInternal(app);
            this.webHostStartedEvent.Set();
        }

        /// <inheritdoc/>
        public void ConfigureServices(ServiceRegistry services)
        {
            this.ConfigureServicesInternal(services);
        }

        /// <inheritdoc/>
        public sealed override void Init()
        {
            base.Init();

            this.LoadAllPlugins();

            this.Host = CloudHost.RunAsync(this.ApplicationContext, this.ConfigureServices, this.ConfigureApp);

            this.webHostStartedEvent.WaitOne();

            this.SetPluginContainers();

            this.OnInit();

            this.InitPlugins();
        }

        /// <inheritdoc/>
        public void WaitForShutdown()
        {
            if (this.Host is null)
            {
                this.Logger.LogError("Cannot wait for shutdown before initialization. Initialize module first.");
                return;
            }

            this.webHostStartedEvent.WaitOne();
            this.Host.WaitForShutdown();
        }
    }
}
