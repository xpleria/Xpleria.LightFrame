// -------------------------------------------------------------------------------
// <copyright file="ICloudModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The interface for an Application Module.
/// </summary>
public interface ICloudModule : IWebModule
{
    /// <summary>
    /// Block the calling thread until shutdown is triggered via Ctrl+C or SIGTERM.
    /// </summary>
    void WaitForShutdown();

    /// <summary>
    /// Asynchronously waits until shutdown is triggered via Ctrl+C or SIGTERM.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel waiting; it does not itself trigger shutdown.</param>
    /// <returns>A task that completes once the host has shut down.</returns>
    /// <remarks>
    /// The default implementation wraps <see cref="WaitForShutdown"/> on a background thread.
    /// CloudModule overrides this with a genuinely awaitable wait.
    /// </remarks>
    Task WaitForShutdownAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.WaitForShutdown, cancellationToken);
    }
}
