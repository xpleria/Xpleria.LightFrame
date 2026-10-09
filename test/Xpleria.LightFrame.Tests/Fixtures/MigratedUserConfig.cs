// -------------------------------------------------------------------------------
// <copyright file="MigratedUserConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using Xpleria.LightFrame.Configuration;

/// <summary>
/// The component config the legacy-store migrator tests write values into.
/// </summary>
public sealed class MigratedUserConfig : ComponentConfig<MigratedSettings>
{
    /// <inheritdoc/>
    public override string RelativePath => "legacy/migrated";

    /// <inheritdoc/>
    public override string SectionName => "Migrated";

    /// <inheritdoc/>
    public override bool UserEditable => true;
}
