// -------------------------------------------------------------------------------
// <copyright file="WebApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using System.Linq;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.Web.SignalR.Hubs;

/// <summary>
/// The class for a console application.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="WebApplication"/> class.
/// </remarks>
/// <param name="container">The application-wide IoC container.</param>
/// <param name="applicationStartupConfig">The startup configuration of the application.</param>
/// <param name="logger">The logging service.</param>
public class WebApplication(IServiceProvider container, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger) : BaseApplication(container, applicationStartupConfig, logger)
{
    /// <summary>
    /// Gets the notification hub context.
    /// </summary>
    protected IHubContext<NotificationHub> NotificationHubContext => this.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();

    /// <inheritdoc/>
    public override void Notify(string message, NotificationType notificationType)
    {
        try
        {
            this.NotificationHubContext.Clients.All.SendAsync("Notify", message, notificationType.ToString());
        }
        catch (Exception e)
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