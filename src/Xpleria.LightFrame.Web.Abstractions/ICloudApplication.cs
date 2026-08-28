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
    /// Asynchronously waits until the application host begins shutting down.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the wait; cancellation does not itself trigger host shutdown.</param>
    /// <returns>A task that completes when the application host begins shutting down.</returns>
    Task WaitForShutdownAsync(CancellationToken cancellationToken = default);
}