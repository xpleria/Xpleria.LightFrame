// -------------------------------------------------------------------------------
// <copyright file="IModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Collections.Generic;
using Mono.Options;

/// <summary>
/// The interface for an Application Module.
/// </summary>
public interface IModule : IComponent
{
    /// <summary>
    /// Gets the command line options.
    /// </summary>
    OptionSet CommandLineOptions { get; }

    /// <summary>
    /// Gets a value indicating whether the module is enabled or not.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Disables the module and all its plugins. The web host (if any) remains running.
    /// </summary>
    /// <returns>Returns true if disabling the module was successful.</returns>
    bool Disable();

    /// <summary>
    /// Enables the module and all its plugins.
    /// </summary>
    /// <returns>Returns true if enabling the module was successful.</returns>
    bool Enable();

    /// <summary>
    /// Gets the list of loaded plugins.
    /// </summary>
    /// <returns>The list of loaded plugins.</returns>
    IList<IPlugin> GetLoadedPlugins();
}