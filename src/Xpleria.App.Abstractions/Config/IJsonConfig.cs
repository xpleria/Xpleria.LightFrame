// -------------------------------------------------------------------------------
// <copyright file="IJsonConfig.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    using System;

    /// <summary>
    /// The base class for a config object.
    /// </summary>
    public interface IJsonConfig
    {
        /// <summary>
        /// The event fired when the config is updated.
        /// </summary>
        event EventHandler<ConfigUpdatedEventArgs> ConfigUpdated;

        /// <summary>
        /// Gets or the JSON Schema of the component.
        /// </summary>
        string Schema { get; }

        /// <summary>
        /// Resets the config to default values.
        /// </summary>
        void ResetToDefaults();

        /// <summary>
        /// Serializes the config object.
        /// </summary>
        /// <returns>Returns the serialized string in JSON format.</returns>
        string Serialize();

        /// <summary>
        /// Deserializes the given JSON format string and updates
        /// object properties to the new values.
        /// </summary>
        /// <param name="updatedJsonConfig">The string in JSON format.</param>
        /// <returns>Returns the deserialized config object.</returns>
        IJsonConfig UpdateConfig(string updatedJsonConfig);
    }
}