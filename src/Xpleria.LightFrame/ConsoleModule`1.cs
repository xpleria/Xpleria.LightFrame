// -------------------------------------------------------------------------------
// <copyright file="ConsoleModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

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
}