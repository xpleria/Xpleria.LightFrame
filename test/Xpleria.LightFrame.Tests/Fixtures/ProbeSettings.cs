// -------------------------------------------------------------------------------
// <copyright file="ProbeSettings.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

/// <summary>
/// The settings POCO of <see cref="ProbeComponentConfig"/>.
/// </summary>
public sealed class ProbeSettings
{
    /// <summary>
    /// Gets or sets the theme.
    /// </summary>
    public string Theme { get; set; } = "Dark";

    /// <summary>
    /// Gets or sets the language.
    /// </summary>
    public string Language { get; set; } = "en-US";
}
