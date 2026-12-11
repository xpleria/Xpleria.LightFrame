// -------------------------------------------------------------------------------
// <copyright file="MigratedSettings.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

/// <summary>
/// The settings POCO of <see cref="MigratedUserConfig"/>. Its full name
/// (<c>Xpleria.LightFrame.Tests.Fixtures.MigratedSettings</c>) is what the legacy store keys are
/// matched against — first character lower-cased, with a version tail that must be ignored.
/// </summary>
public sealed class MigratedSettings
{
    /// <summary>
    /// Gets or sets a configuration parameter.
    /// </summary>
    public string ConfigParameter { get; set; } = "some-value";

    /// <summary>
    /// Gets or sets another configuration parameter.
    /// </summary>
    public string AnotherParameter { get; set; } = "another value";
}
