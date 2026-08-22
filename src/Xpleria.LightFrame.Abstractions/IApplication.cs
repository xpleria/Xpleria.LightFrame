// -------------------------------------------------------------------------------
// <copyright file="IApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// An interface that defines an Application object.
/// </summary>
public interface IApplication : IComponent
{
    /// <summary>
    /// Blocks the calling thread until initialization is complete.
    /// </summary>
    void WaitForInitialization();

    /// <summary>
    /// Asynchronously waits until initialization is complete.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel waiting. It does not cancel initialization itself.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    /// <remarks>
    /// The default implementation wraps <see cref="WaitForInitialization"/> on a background thread.
    /// Concrete applications should override this for a genuinely non-blocking wait (for example,
    /// completing a <c>TaskCompletionSource</c> instead of a <c>ManualResetEvent</c>).
    /// </remarks>
    Task WaitForInitializationAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.WaitForInitialization, cancellationToken);
    }
}
