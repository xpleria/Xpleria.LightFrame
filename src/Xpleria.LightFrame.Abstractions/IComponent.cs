// -------------------------------------------------------------------------------
// <copyright file="IComponent.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Threading;
using System.Threading.Tasks;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;

/// <summary>
/// An interface that defines structure of a components info.
/// </summary>
public interface IComponent
{
    /// <summary>
    /// Gets the component config of the application.
    /// </summary>
    IComponentConfig ComponentConfig { get; }

    /// <summary>
    /// Gets the type of component: Application, Module or Plugin.
    /// </summary>
    ComponentType ComponentType { get; }

    /// <summary>
    /// Gets the icon identifier for the component.
    /// </summary>
    string Icon { get; }

    /// <summary>
    /// Gets the name of the Component.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Initializes the Component.
    /// </summary>
    void Init();

    /// <summary>
    /// Asynchronously initializes the Component.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the wait for initialization. It does not necessarily cancel work that has already started.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    /// <remarks>
    /// The default implementation simply invokes <see cref="Init"/> on a background thread so that
    /// existing implementations keep working unmodified. Components that perform genuinely
    /// asynchronous work during initialization (for example, starting a web host) should override
    /// this member directly instead of relying on the default.
    /// </remarks>
    Task InitAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.Init, cancellationToken);
    }
}
