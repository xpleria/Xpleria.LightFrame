// -------------------------------------------------------------------------------
// <copyright file="IConfigContainer.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    using System.Collections.Generic;

    /// <summary>
    /// The common container for the application, modules and plugins.
    /// </summary>
    public interface IConfigContainer
    {
        /// <summary>
        /// Gets the list of config for application, modules and plugins.
        /// </summary>
        IDictionary<string, IJsonConfig> List { get; }
    }
}
