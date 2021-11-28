// -------------------------------------------------------------------------------
// <copyright file="ConfigUpdatedEventArgs.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    using System;

    /// <summary>
    /// The event args for the ConfigUpdated event.
    /// </summary>
    public class ConfigUpdatedEventArgs : EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ConfigUpdatedEventArgs"/> class.
        /// </summary>
        /// <param name="jsonConfig">The updated JSON config.</param>
        public ConfigUpdatedEventArgs(IJsonConfig jsonConfig)
        {
            this.JsonConfig = jsonConfig;
        }

        /// <summary>
        /// Gets the updated JSON config.
        /// </summary>
        public IJsonConfig JsonConfig { get; }
    }
}
