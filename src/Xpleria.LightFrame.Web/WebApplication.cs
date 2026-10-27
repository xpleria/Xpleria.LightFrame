// -------------------------------------------------------------------------------
// <copyright file="WebApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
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
/// <param name="applicationStartupConfig">The startup configuration of the application.</param>
/// <param name="logger">The logging service.</param>
public class WebApplication(IApplicationStartupConfig applicationStartupConfig, ILogger<WebApplication> logger) : BaseApplication(applicationStartupConfig, logger)
{
    /// <summary>
    /// Gets the notification hub context.
    /// </summary>
    protected IHubContext<NotificationHub> NotificationHubContext => this.ServiceProvider.GetRequiredService<IHubContext<NotificationHub>>();

    /// <summary>
    /// The pipeline-moment seam (compose → load → pipeline → start): applies the loaded modules'
    /// declarations to the built <see cref="Microsoft.AspNetCore.Builder.WebApplication"/>. The
    /// signature lands in Phase 2; Phase 5's host-owned web path body-swaps the pipeline into
    /// this method, so nothing re-types the mapping code between now and then.
    /// </summary>
    /// <param name="app">The web application built by the host, after the load moment completes.</param>
    protected virtual void ConfigureAppInternal(Microsoft.AspNetCore.Builder.WebApplication app)
    {
    }

    /// <inheritdoc/>
    public override async Task NotifyAsync(string message, NotificationType notificationType)
    {
        await this.SendNotificationAsync(message, notificationType).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task NotifyAsync(string message, NotificationType notificationType, int duration)
    {
        await this.SendNotificationAsync(message, notificationType, duration).ConfigureAwait(false);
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
            this.Logger.LogError(e, "Please check if framework hubs were added to the service collection: {message}", e.Message);
        }
    }
}