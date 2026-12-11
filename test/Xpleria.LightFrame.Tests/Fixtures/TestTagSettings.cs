// -------------------------------------------------------------------------------
// <copyright file="TestTagSettings.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System.Collections.Generic;

/// <summary>
/// The settings POCO of <see cref="TestTagConfig"/>.
/// </summary>
public sealed class TestTagSettings
{
    /// <summary>
    /// Gets or sets the tag list.
    /// </summary>
    public IReadOnlyList<string> Tags { get; set; } = ["tag1", "tag2"];
}
