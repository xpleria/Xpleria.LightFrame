// -------------------------------------------------------------------------------
// <copyright file="TestDevSettings.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

/// <summary>
/// The settings POCO of <see cref="TestDevConfig"/>.
/// </summary>
public sealed class TestDevSettings
{
    /// <summary>
    /// Gets or sets a developer-only parameter.
    /// </summary>
    public string Parameter { get; set; } = "default-parameter";
}
