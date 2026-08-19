// -------------------------------------------------------------------------------
// <copyright file="ConfigStoreUpdatedEventArgs.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System;

/// <summary>
/// The event args for the ConfigUpdated event.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ConfigStoreUpdatedEventArgs"/> class.
/// </remarks>
/// <param name="configStore">The config store that was updated.</param>
public class ConfigStoreUpdatedEventArgs(IConfigStore configStore) : EventArgs
{
    /// <summary>
    /// Gets the updated config store.
    /// </summary>
    public IConfigStore ConfigStore { get; } = configStore;
}