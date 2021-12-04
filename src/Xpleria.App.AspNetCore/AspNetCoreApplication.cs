// -------------------------------------------------------------------------------
// <copyright file="AspNetCoreApplication.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using System.Linq;
    using Lamar;
    using Lamar.IoC;
    using Microsoft.AspNetCore.SignalR;
    using Microsoft.Extensions.Logging;
    using Xpleria.App;
    using Xpleria.App.AspNetCore.SignalR.Hubs;
    using Xpleria.App.Service;

    /// <summary>
    /// The class for a console application.
    /// </summary>
    public class AspNetCoreApplication : BaseApplication
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="AspNetCoreApplication"/> class.
        /// </summary>
        /// <param name="container">The application-wide IoC container.</param>
        /// <param name="applicationStartupConfig">The startup configuration of the application.</param>
        /// <param name="logger">The logging service.</param>
        public AspNetCoreApplication(IContainer container, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger)
            : base(container, applicationStartupConfig, logger)
        {
        }

        /// <summary>
        /// Gets the notification hub context.
        /// </summary>
        protected IHubContext<NotificationHub> NotificationHubContext => this.Container.GetInstance<IHubContext<NotificationHub>>();

        /// <inheritdoc/>
        public override void Notify(string message, NotificationType notificationType)
        {
            try
            {
                this.NotificationHubContext.Clients.All.SendAsync("Notify", message, notificationType.ToString());
            }
            catch (LamarMissingRegistrationException e)
            {
                this.Logger.LogError(e, "Please check if framework hubs were added to the IoC container: {message}", e.Message);
            }
        }

        /// <inheritdoc/>
        protected override bool CheckModuleForConflicts(IModule module)
        {
            if (module is not ISelfHostModule selfHostModule)
            {
                return false;
            }

            var conflictedModules = this.LoadedModules.OfType<ISelfHostModule>().Where(m =>
            {
                var conflicted = selfHostModule.SelfHostSettings?.Url?.Equals(m.SelfHostSettings?.Url) == true;
                if (conflicted)
                {
                    this.Logger.LogError(" xx Cannot load '{moduleFullName}'. The URL for the module is conflicting with '{conflictingModuleFullName}'.", module.GetType().FullName, m.GetType().FullName);
                }

                return conflicted;
            });

            if (conflictedModules.Any())
            {
                this.ConflictedModules.Add(module);
            }

            return conflictedModules.Any() || base.CheckModuleForConflicts(module);
        }
    }
}
