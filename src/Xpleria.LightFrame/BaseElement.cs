// -------------------------------------------------------------------------------
// <copyright file="BaseElement.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Threading;
using System.Threading.Tasks;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// The base class for application elements.
/// </summary>
public abstract class BaseElement : IElement
{
    private string name = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseElement"/> class.
    /// </summary>
    /// <param name="name">The name of the element.</param>
    /// <param name="componentType">The type of element.</param>
    protected BaseElement(string name, ComponentType componentType)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentException("Element name cannot be null or empty.", nameof(name));
        }

        this.name = name;
        this.ComponentType = componentType;
    }

    /// <inheritdoc/>
    public ComponentType ComponentType { get; }

    /// <inheritdoc/>
    public virtual IElementConfig ElementConfig { get; protected set; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

    /// <inheritdoc/>
    public virtual string? Icon { get; set; } = string.Empty;

#pragma warning disable S2292 // The backing field allows constructor initialization without virtual setter dispatch.
    /// <inheritdoc/>
    public virtual string Name
    {
        get => this.name;
        protected set => this.name = value;
    }
#pragma warning restore S2292

    /// <summary>
    /// Gets or sets a value indicating whether the element has been initialized.
    /// </summary>
    protected bool IsInitialized { get; set; }

    /// <inheritdoc/>
    public virtual async Task InitAsync(CancellationToken cancellationToken = default)
    {
        if (this.IsInitialized)
        {
            this.OnAlreadyInitialized();
            return;
        }

        await this.OnBeforeInitAsync(cancellationToken).ConfigureAwait(false);
        await this.OnInitAsync(cancellationToken).ConfigureAwait(false);
        this.CompleteInitialization();
    }

    /// <summary>
    /// Marks the element as initialized after the init pipeline succeeds.
    /// </summary>
    protected void CompleteInitialization() => this.IsInitialized = true;

    /// <summary>
    /// Called when initialization is requested after the element is already initialized.
    /// </summary>
    protected virtual void OnAlreadyInitialized()
    {
    }

    /// <summary>
    /// Called before initialization starts.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once pre-initialization work has finished.</returns>
    protected virtual Task OnBeforeInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Override this instead for asynchronous initialization.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    protected virtual Task OnInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
