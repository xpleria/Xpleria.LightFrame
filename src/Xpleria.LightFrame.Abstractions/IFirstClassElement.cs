// -------------------------------------------------------------------------------
// <copyright file="IFirstClassElement.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

/// <summary>
/// An interface that defines the common structure of application elements.
/// </summary>
public interface IFirstClassElement : IElement
{
    /// <summary>
    /// Shuts the application down in an orderly fashion: cascades
    /// <see cref="IModule{TComponent, TPlugin}.DisablePluginsAsync"/> to every loaded module.
    /// </summary>
    /// <param name="cancellationToken">A token bounding how long shutdown is allowed to take.</param>
    /// <returns>A task that completes once the application has shut down.</returns>
    Task ShutdownAsync(CancellationToken cancellationToken = default);
}
