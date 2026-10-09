// -------------------------------------------------------------------------------
// <copyright file="TestUserConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using Xpleria.LightFrame.Configuration;

/// <summary>
/// A user-editable, reload-on-change component config used by the lifecycle and update tests.
/// </summary>
public sealed class TestUserConfig : ComponentConfig<TestUserSettings>
{
    /// <inheritdoc/>
    public override string RelativePath => "user/user-settings";

    /// <inheritdoc/>
    public override string SectionName => "UserSettings";

    /// <inheritdoc/>
    public override bool ReloadOnChange => true;

    /// <inheritdoc/>
    public override bool UserEditable => true;
}
