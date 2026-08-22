// -------------------------------------------------------------------------------
// <copyright file="WebApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using System.Linq;
using System.Threading.Tasks;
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
        _ = this.SendNotificationAsync(message, notificationType);
    }

    /// <inheritdoc/>
    public override void Notify(string message, NotificationType notificationType, int duration)
    {
        _ = this.SendNotificationAsync(message, notificationType, duration);
    }

    /// <inheritdoc/>
    public override async Task NotifyAsync(string message, NotificationType notificationType)
    {
        await this.SendNotificationAsync(message, notificationType);
    }

    /// <inheritdoc/>
    public override async Task NotifyAsync(string message, NotificationType notificationType, int duration)
    {
        await this.SendNotificationAsync(message, notificationType, duration);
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

    private async Task SendNotificationAsync(string message, NotificationType type, int? duration = null)
    {
        try
        {
            if (duration.HasValue)
            {
                await this.NotificationHubContext.Clients.All.SendAsync("Notify", message, type.ToString(), duration.Value).ConfigureAwait(false);
            }
            else
            {
                await this.NotificationHubContext.Clients.All.SendAsync("Notify", message, type.ToString()).ConfigureAwait(false);
            }
        }
        catch (Exception e)
        {
            this.Logger.LogError(e, "Please check if framework hubs were added to the IoC container: {message}", e.Message);
        }
    }
}