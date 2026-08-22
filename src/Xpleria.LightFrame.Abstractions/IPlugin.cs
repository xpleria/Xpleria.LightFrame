// -------------------------------------------------------------------------------
// <copyright file="IPlugin.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// The interface for an Application Module.
/// </summary>
public interface IPlugin : IComponent
{
    /// <summary>
    /// Gets a value indicating whether the plugin is enabled or not.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Configures the container of the module to which the plugin belongs
    /// by injecting dependencies implemented by the plugin.
    /// </summary>
    /// <param name="services">The service registry of the container.</param>
    /// <remarks>
    /// This intentionally has no async counterpart: registering services with an
    /// <see cref="IServiceCollection"/> is in-memory descriptor bookkeeping, never I/O, and
    /// ASP.NET Core's own <c>ConfigureServices</c> convention that this mirrors is sync-only too.
    /// </remarks>
    void ConfigureServices(IServiceCollection services);

    /// <summary>
    /// Disables the plugin.
    /// </summary>
    /// <returns>Returns true if disabling the plugin was successful.</returns>
    bool Disable();

    /// <summary>
    /// Asynchronously disables the plugin.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns true if disabling the plugin was successful.</returns>
    /// <remarks>
    /// The default implementation invokes <see cref="Disable"/> on a background thread. Plugins
    /// that release real resources (connections, file handles, background workers) when disabled
    /// should override this member instead.
    /// </remarks>
    Task<bool> DisableAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.Disable, cancellationToken);
    }

    /// <summary>
    /// Enables the plugin.
    /// </summary>
    /// <returns>Returns true if enabling the plugin was successful.</returns>
    bool Enable();

    /// <summary>
    /// Asynchronously enables the plugin.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>Returns true if enabling the plugin was successful.</returns>
    /// <remarks>
    /// The default implementation invokes <see cref="Enable"/> on a background thread. Plugins
    /// that acquire real resources when enabled should override this member instead.
    /// </remarks>
    Task<bool> EnableAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.Enable, cancellationToken);
    }

    /// <summary>
    /// Initializes the Component.
    /// </summary>
    /// <param name="serviceProvider">The service provider of the module to which the plugin belongs.</param>
    /// <remarks>
    /// This is a lightweight field assignment (no I/O), so it intentionally has no async counterpart.
    /// </remarks>
    void SetServiceProvider(IServiceProvider serviceProvider);
}
