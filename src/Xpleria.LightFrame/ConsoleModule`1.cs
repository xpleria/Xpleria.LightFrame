// -------------------------------------------------------------------------------
// <copyright file="ConsoleModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
/// <remarks>
/// Initializes a new instance of the <see cref="ConsoleModule{TPlugin}"/> class.
/// </remarks>
/// <param name="moduleName">The name of the module.</param>
/// <param name="logger">The logging service.</param>
/// <param name="applicationContainer">The application's IoC Container.</param>
public abstract class ConsoleModule<TPlugin>(string moduleName, IServiceProvider applicationContainer, ILogger<ConsoleModule<TPlugin>> logger)
    : BaseModule<TPlugin>(moduleName, applicationContainer, logger), IModule
    where TPlugin : IPlugin
{
    /// <summary>
    /// The init method initiates the loading of the plugins and
    /// calls the <see cref="BaseModule{TPlugin}.ConfigureServices(IServiceCollection)"/> of the module
    /// and the loaded plugins. It will be called by the
    /// application at the end of application configuration.
    /// </summary>
    public sealed override void Init()
    {
        this.LoadAllPlugins();

        var services = new ServiceCollection();

        this.ConfigureBaseServices(services);
        this.ConfigureServices(services);
        this.ServiceProvider = services.BuildServiceProvider();

        this.SetPluginContainers();

        this.OnInit();

        this.InitPlugins();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Unlike the web/cloud/self-host modules, a console module has no host start-up to wait on, so
    /// this genuinely runs the same pipeline as <see cref="Init"/> without ever blocking a thread -
    /// only <see cref="BaseModule{TPlugin}.InitPluginsAsync"/> gets a real chance to overlap plugin
    /// initialization work.
    /// </remarks>
    public sealed override async Task InitAsync(CancellationToken cancellationToken = default)
    {
        this.LoadAllPlugins();

        var services = new ServiceCollection();

        this.ConfigureBaseServices(services);
        this.ConfigureServices(services);
        this.ServiceProvider = services.BuildServiceProvider();

        this.SetPluginContainers();

        await this.OnInitAsync(cancellationToken).ConfigureAwait(false);

        await this.InitPluginsAsync(cancellationToken).ConfigureAwait(false);
    }
}
