// -------------------------------------------------------------------------------
// <copyright file="IModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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
    /// Asynchronously disables the module and all its plugins. The web host (if any) remains running.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns true if disabling the module was successful.</returns>
    /// <remarks>
    /// The default implementation invokes <see cref="Disable"/> on a background thread. Modules whose
    /// plugins do real asynchronous work when disabling (closing connections, flushing state, and so on)
    /// should override this member for a genuinely asynchronous cascade.
    /// </remarks>
    Task<bool> DisableAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.Disable, cancellationToken);
    }

    /// <summary>
    /// Enables the module and all its plugins.
    /// </summary>
    /// <returns>Returns true if enabling the module was successful.</returns>
    bool Enable();

    /// <summary>
    /// Asynchronously enables the module and all its plugins.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns true if enabling the module was successful.</returns>
    /// <remarks>
    /// The default implementation invokes <see cref="Enable"/> on a background thread. Modules whose
    /// plugins do real asynchronous work when enabling should override this member for a genuinely
    /// asynchronous cascade.
    /// </remarks>
    Task<bool> EnableAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.Enable, cancellationToken);
    }

    /// <summary>
    /// Gets the list of loaded plugins.
    /// </summary>
    /// <returns>The list of loaded plugins.</returns>
    IList<IPlugin> GetLoadedPlugins();
}
