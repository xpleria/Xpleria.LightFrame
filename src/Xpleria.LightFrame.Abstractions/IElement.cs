// -------------------------------------------------------------------------------
// <copyright file="IElement.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Threading;
using System.Threading.Tasks;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// An interface that defines the common structure of application elements.
/// </summary>
public interface IElement
{
    /// <summary>
    /// Gets the type of element: Application, Module or Plugin.
    /// </summary>
    ComponentType ComponentType { get; }

    /// <summary>
    /// Gets the element config.
    /// </summary>
    IElementConfig ElementConfig { get; }

    /// <summary>
    /// Gets the icon identifier for the element.
    /// </summary>
    string? Icon { get; }

    /// <summary>
    /// Gets the name of the element.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Asynchronously initializes the element.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the wait for initialization. It does not necessarily cancel work that has already started.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    /// <remarks>
    /// Elements that perform genuinely asynchronous work during initialization should override this member directly.
    /// </remarks>
    Task InitAsync(CancellationToken cancellationToken = default);
}
