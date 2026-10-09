// -------------------------------------------------------------------------------
// <copyright file="TestTagConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using Xpleria.LightFrame.Configuration;

/// <summary>
/// A user-editable component config whose settings carry an array, pinning the array-replace
/// merge semantics of the write path.
/// </summary>
public sealed class TestTagConfig : ComponentConfig<TestTagSettings>
{
    /// <inheritdoc/>
    public override string RelativePath => "user/tags";

    /// <inheritdoc/>
    public override string SectionName => "Tags";

    /// <inheritdoc/>
    public override bool UserEditable => true;
}
