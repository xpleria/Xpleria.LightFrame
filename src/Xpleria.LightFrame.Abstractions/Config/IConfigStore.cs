// -------------------------------------------------------------------------------
// <copyright file="IConfigStore.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System.Collections.Generic;

/// <summary>
/// The common store for configuration for the application, modules and plugins.
/// </summary>
public interface IConfigStore
{
    /// <summary>
    /// Gets the list of config for application, modules and plugins.
    /// </summary>
    IDictionary<string, IJsonConfig> List { get; }
}