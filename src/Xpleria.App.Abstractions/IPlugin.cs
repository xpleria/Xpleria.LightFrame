// -------------------------------------------------------------------------------
// <copyright file="IPlugin.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using AutoMapper;
    using Lamar;

    /// <summary>
    /// The interface for an Application Module.
    /// </summary>
    public interface IPlugin : IComponent
    {
        /// <summary>
        /// Gets a value indicating whether the plugin is enabled or not.
        /// </summary>
        bool IsEnabled { get; }

        /// <summary>
        /// Configures the container of the module to which the plugin belongs
        /// by injecting dependencies implemented by the plugin.
        /// </summary>
        /// <param name="services">The service registry of the container.</param>
        void ConfigureContainer(ServiceRegistry services);

        /// <summary>
        /// Configures the AutoMapper instance.
        /// </summary>
        /// <param name="config">The mapper configuration expression.</param>
        void ConfigureMapper(IMapperConfigurationExpression config);

        /// <summary>
        /// Disables the plugin.
        /// </summary>
        /// <returns>Returns true if disabling the plugin was successful.</returns>
        bool Disable();

        /// <summary>
        /// Enables the plugin.
        /// </summary>
        /// <returns>Returns true if enabling the plugin was successful.</returns>
        bool Enable();

        /// <summary>
        /// Initializes the Component.
        /// </summary>
        /// <param name="moduleContainer">The IoC container of the module to which the plugin belongs.</param>
        void SetContainer(IContainer moduleContainer);
    }
}
