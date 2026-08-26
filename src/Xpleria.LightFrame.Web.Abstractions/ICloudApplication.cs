// -------------------------------------------------------------------------------
// <copyright file="ICloudApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

/// <summary>
/// An interface that defines an Application object.
/// </summary>
public interface ICloudApplication : IApplication
{
    /// <summary>
    /// Blocks the calling thread until the application host begins shutting down.
    /// </summary>
    void WaitForShutdown();

    /// <summary>
    /// Asynchronously waits until the application host begins shutting down.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the wait; cancellation does not itself trigger host shutdown.</param>
    /// <returns>A task that completes when the application host begins shutting down.</returns>
    /// <remarks>
    /// Implementations may provide a genuinely awaitable wait or adapt the synchronous
    /// <see cref="WaitForShutdown"/> implementation.
    /// </remarks>
    Task WaitForShutdownAsync(CancellationToken cancellationToken = default);
}