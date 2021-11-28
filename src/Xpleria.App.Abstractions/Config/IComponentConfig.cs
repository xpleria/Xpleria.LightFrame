// -------------------------------------------------------------------------------
// <copyright file="IComponentConfig.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    /// <summary>
    /// The interface for JSON Config Schema List that contains
    /// the JSON schema for the config of the application, modules
    /// and plugins.
    /// </summary>
    public interface IComponentConfig
    {
        /// <summary>
        /// Gets or sets the dev JSON config of the application.
        /// </summary>
        IJsonConfig DevConfig { get; set; }

        /// <summary>
        /// Gets or sets the user JSON config of the application.
        /// </summary>
        IJsonConfig UserSettings { get; set; }
    }
}