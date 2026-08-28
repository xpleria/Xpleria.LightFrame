// -------------------------------------------------------------------------------
// <copyright file="CloudApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Cloud;

using Microsoft.Extensions.Logging;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.Web;

/// <summary>
/// The base class for a web application.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="CloudApplication"/> class
/// and loads all the modules.
/// </remarks>
/// <param name="serviceProvider">The application-wide service provider.</param>
/// <param name="applicationStartupConfig">The startup configuration of the application.</param>
/// <param name="logger">The logging service.</param>
public class CloudApplication(IServiceProvider serviceProvider, IApplicationStartupConfig applicationStartupConfig, ILogger<CloudApplication> logger) : BaseApplication(serviceProvider, applicationStartupConfig, logger), ICloudApplication
{
    /// <inheritdoc/>
    public override Task NotifyAsync(string message, NotificationType notificationType) => Task.CompletedTask;

    /// <inheritdoc/>
    public override Task NotifyAsync(string message, NotificationType notificationType, int duration) => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task WaitForShutdownAsync(CancellationToken cancellationToken = default)
    {
        if (!this.IsInitialized)
        {
            this.Logger.LogError("Cannot wait for shutdown before initialization. Initialize application first.");
            return;
        }

        var cloudModule = this.LoadedModules.OfType<ICloudModule>().FirstOrDefault(m => m is not null);
        if (cloudModule != null)
        {
            await cloudModule.WaitForShutdownAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    protected override async Task OnInitAsync(CancellationToken cancellationToken = default)
    {
        await base.OnInitAsync(cancellationToken).ConfigureAwait(false);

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
}