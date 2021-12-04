// -------------------------------------------------------------------------------
// <copyright file="CloudApplication.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Cloud
{
    using System.Linq;
    using System.Linq.Expressions;
    using Lamar;
    using Microsoft.Extensions.Logging;
    using Xpleria.App.AspNetCore;
    using Xpleria.App.Service;

    /// <summary>
    /// The base class for a web application.
    /// </summary>
    public class CloudApplication : BaseApplication, ICloudApplication
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="CloudApplication"/> class
        /// and loads all the modules.
        /// </summary>
        /// <param name="container">The application-wide IoC container.</param>
        /// <param name="applicationStartupConfig">The startup configuration of the application.</param>
        /// <param name="logger">The loggin service.</param>
        public CloudApplication(IContainer container, IApplicationStartupConfig applicationStartupConfig, ILogger<CloudApplication> logger)
            : base(container, applicationStartupConfig, logger)
        {
        }

        /// <inheritdoc/>
        public void WaitForShutdown()
        {
            if (!this.IsInitialized)
            {
                this.Logger.LogError("Cannot wait for shutdown before initialization. Initialize application first.");
                return;
            }

            this.LoadedModules.OfType<ICloudModule>().FirstOrDefault(m => m is not null)?.WaitForShutdown();
        }

        /// <inheritdoc/>
        protected override void OnInit()
        {
            base.OnInit();

            if (!this.LoadedModules.OfType<ICloudModule>().Any())
            {
                this.Logger.LogError("No cloud module was found. Application closing...");
            }
        }

        /// <inheritdoc/>
        protected override bool CheckModuleForConflicts(IModule module)
        {
            if (module is ISelfHostModule)
            {
                this.Logger.LogError("Cannot load module: {module}. Self-Host modules can not be loaded in a cloud application.", module.Name);
                return true;
            }

            if (module is ICloudModule cloudModule)
            {
                var loadedCloudModule = this.LoadedModules.FirstOrDefault(m => m is ICloudModule);
                if (loadedCloudModule != null)
                {
                    this.Logger.LogError("Cannot load module: {module}. Only one cloud module can be loaded per application. Already loaded: {loadedModule}", module.Name, loadedCloudModule.Name);
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc/>
        public override void Notify(string message, NotificationType notificationType) => Expression.Empty();
    }
}
