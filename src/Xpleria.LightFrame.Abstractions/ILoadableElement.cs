// -------------------------------------------------------------------------------
// <copyright file="ILoadableElement.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// An element that supports an explicit, idempotent load step — the load moment of the four
/// lifecycle moments (compose → load → pipeline → start). Load turns container-resolved
/// declarations into loaded state and must run to completion before the web pipeline is built.
/// </summary>
/// <remarks>
/// The members carry default implementations so that adding this interface is a non-breaking,
/// additive change: an implementer that does not participate in loading compiles unchanged and is
/// treated as "already loaded". Note a default interface member can only be invoked through the
/// interface; the framework orchestration always goes through <see cref="IModule"/> and
/// <see cref="IApplication"/>, which is what makes the defaults observable.
/// </remarks>
public interface ILoadableElement
{
    /// <summary>
    /// Gets a value indicating whether the load step has completed successfully.
    /// </summary>
    /// <remarks>
    /// The default (<see langword="true"/>) means "no load step required". Implementers that do
    /// participate in loading report the completion of their single-flight load task.
    /// </remarks>
    bool IsLoaded => true;

    /// <summary>
    /// Runs the load step. Implementations are idempotent: the first call starts the load and
    /// every other caller awaits the same task. A failed load is never retried — the faulted task
    /// is cached so all callers observe the same exception.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the load.</param>
    /// <returns>A task that completes once the load step has run to completion.</returns>
    Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
