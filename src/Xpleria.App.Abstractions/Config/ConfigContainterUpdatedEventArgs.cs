// -------------------------------------------------------------------------------
// <copyright file="ConfigContainterUpdatedEventArgs.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    using System;

    /// <summary>
    /// The event args for the ConfigUpdated event.
    /// </summary>
    public class ConfigContainterUpdatedEventArgs : EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ConfigContainterUpdatedEventArgs"/> class.
        /// </summary>
        /// <param name="configContainer">The config container that was updated.</param>
        public ConfigContainterUpdatedEventArgs(IConfigContainer configContainer)
        {
            this.ConfigContainer = configContainer;
        }

        /// <summary>
        /// Gets the updated config container.
        /// </summary>
        public IConfigContainer ConfigContainer { get; }
    }
}
