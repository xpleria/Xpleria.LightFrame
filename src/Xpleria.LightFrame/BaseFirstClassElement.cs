// -------------------------------------------------------------------------------
// <copyright file="BaseFirstClassElement.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Threading;
using System.Threading.Tasks;
using Xpleria.LightFrame.Enums;

/// <summary>
/// The base class for first-class application elements.
/// </summary>
public abstract class BaseFirstClassElement : BaseElement, IFirstClassElement
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseFirstClassElement"/> class.
    /// </summary>
    /// <param name="name">The name of the element.</param>
    /// <param name="componentType">The type of element.</param>
    protected BaseFirstClassElement(string name, ComponentType componentType)
        : base(name, componentType)
    {
    }

    /// <inheritdoc/>
    public virtual Task ShutdownAsync(CancellationToken cancellationToken = default) => this.OnShutdownAsync(cancellationToken);

    /// <summary>
    /// Override this instead for asynchronous shutdown.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once shutdown has finished.</returns>
    protected virtual Task OnShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
