// -------------------------------------------------------------------------------
// <copyright file="ConsoleModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using Lamar;
    using Microsoft.Extensions.Logging;

    /// <summary>
    /// The abstract class for an application module.
    /// </summary>
    /// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
    public abstract class ConsoleModule<TPlugin> : BaseModule<TPlugin>, IModule
        where TPlugin : IPlugin
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="BaseModule{TPluginType}"/> class.
        /// </summary>
        /// <param name="moduleName">The name of the module.</param>
        /// <param name="logger">The logging service.</param>
        /// <param name="applicationContainer">The application's IoC Container.</param>
        public ConsoleModule(string moduleName, IContainer applicationContainer, ILogger<ConsoleModule<TPlugin>> logger)
            : base(moduleName, applicationContainer, logger)
        {
        }

        /// <summary>
        /// The init method initiates the loading of the plugins and
        /// calls the <see cref="BaseModule{TPlugin}.ConfigureContainer(ServiceRegistry)"/> of the module
        /// and the loaded plugins. It will be called by the
        /// application at the end of application configuration.
        /// </summary>
        public sealed override void Init()
        {
            this.LoadAllPlugins();

            this.Container = new Container(services =>
            {
                this.ConfigureBaseServices(services);
                this.ConfigureContainer(services);
            });

            this.SetPluginContainers();

            this.OnInit();

            this.InitPlugins();
        }
    }
}
