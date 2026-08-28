// -------------------------------------------------------------------------------
// <copyright file="ConsoleModule`2.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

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
}
