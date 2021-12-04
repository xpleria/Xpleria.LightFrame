// -------------------------------------------------------------------------------
// <copyright file="IComponent.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using Xpleria.App.Config;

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
        /// Gets the Font Awesome icon class for the component.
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
    }
}