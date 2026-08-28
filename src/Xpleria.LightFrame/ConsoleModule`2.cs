// -------------------------------------------------------------------------------
// <copyright file="ConsoleModule`2.cs" company="Xpleria.com">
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
/// <typeparam name="TComponent">The interface to be implemented by the module's components.</typeparam>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
/// <remarks>
/// Initializes a new instance of the <see cref="ConsoleModule{TComponent, TPlugin}"/> class.
/// </remarks>
/// <param name="moduleName">The name of the module.</param>
/// <param name="logger">The logging service.</param>
/// <param name="applicationServiceProvider">The application's service provider.</param>
public abstract class ConsoleModule<TComponent, TPlugin>(string moduleName, IServiceProvider applicationServiceProvider, ILogger<ConsoleModule<TComponent, TPlugin>> logger)
    : BaseModule<TComponent, TPlugin>(moduleName, applicationServiceProvider, logger), IModule
    where TComponent : class, IComponent
    where TPlugin : IPlugin
{
    /// <inheritdoc/>
    public sealed override async Task InitAsync(CancellationToken cancellationToken = default)
    {
        this.LoadAllPlugins();
        this.LoadAllComponents();

        var services = new ServiceCollection();

        this.ConfigureBaseServices(services);
        this.ConfigureServices(services);
        this.ServiceProvider = services.BuildServiceProvider();

        this.SetPluginServiceProviders();
        this.SetComponentServiceProviders();

        await this.OnInitAsync(cancellationToken).ConfigureAwait(false);

        await this.InitComponentsAsync(cancellationToken).ConfigureAwait(false);
        await this.InitPluginsAsync(cancellationToken).ConfigureAwait(false);
    }
}
