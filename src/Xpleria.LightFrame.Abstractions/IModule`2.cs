// -------------------------------------------------------------------------------
// <copyright file="IModule`2.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// The interface for an Application Module.
/// </summary>
/// <typeparam name="TComponent">The type of the component.</typeparam>
/// <typeparam name="TPlugin">The type of the plugin.</typeparam>
public interface IModule<TComponent, TPlugin> : IModule<TComponent>
    where TComponent : IComponent
    where TPlugin : IPlugin
{
    /// <summary>
    /// Disables all plugins associated with this module.
    /// </summary>
    /// <returns>A task that completes with a value indicating whether the operation was successful.</returns>
    Task<bool> DisablePluginsAsync();

    /// <summary>
    /// Gets the loaded plugins that implement the specified module-defined interface.
    /// </summary>
    /// <returns>A copy of the loaded plugins implementing <typeparamref name="TPlugin"/>.</returns>
    IList<TPlugin> GetLoadedPlugins();
}
