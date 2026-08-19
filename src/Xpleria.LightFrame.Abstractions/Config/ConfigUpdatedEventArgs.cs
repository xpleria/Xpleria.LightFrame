// -------------------------------------------------------------------------------
// <copyright file="ConfigUpdatedEventArgs.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System;

/// <summary>
/// The event args for the ConfigUpdated event.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ConfigUpdatedEventArgs"/> class.
/// </remarks>
/// <param name="jsonConfig">The updated JSON config.</param>
public class ConfigUpdatedEventArgs(IJsonConfig jsonConfig) : EventArgs
{
    /// <summary>
    /// Gets the updated JSON config.
    /// </summary>
    public IJsonConfig JsonConfig { get; } = jsonConfig;
}