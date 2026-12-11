// -------------------------------------------------------------------------------
// <copyright file="TestDevConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using Xpleria.LightFrame.Configuration;

/// <summary>
/// A deliberately <b>non</b>-user-editable component config (dev config): the settings hub must
/// never be able to write it — the write path rejects it by design.
/// </summary>
public sealed class TestDevConfig : ComponentConfig<TestDevSettings>
{
    /// <inheritdoc/>
    public override string RelativePath => "user/user-settings";

    /// <inheritdoc/>
    public override string SectionName => "DevSettings";

    /// <inheritdoc/>
    public override bool UserEditable => false;
}
