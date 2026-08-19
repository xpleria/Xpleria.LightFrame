// -------------------------------------------------------------------------------
// <copyright file="IPlugin.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using AutoMapper;
using System;
using Microsoft.Extensions.DependencyInjection;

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
    void ConfigureServices(IServiceCollection services);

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
    /// <param name="serviceProvider">The service provider of the module to which the plugin belongs.</param>
    void SetServiceProvider(IServiceProvider serviceProvider);
}