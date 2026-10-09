// -------------------------------------------------------------------------------
// <copyright file="ProbeComponentConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using Xpleria.LightFrame.Configuration;

/// <summary>
/// A probe component config the assembly scan must discover and register as an <b>instance</b>
/// (the compose pass reads descriptors before the host is built — a type-only registration would
/// materialize copies).
/// </summary>
public sealed class ProbeComponentConfig : ComponentConfig<ProbeSettings>
{
    /// <inheritdoc/>
    public override string RelativePath => "probe/probe-settings";

    /// <inheritdoc/>
    public override string SectionName => "ProbeSettings";

    /// <inheritdoc/>
    public override bool ReloadOnChange => true;

    /// <inheritdoc/>
    public override bool UserEditable => true;
}
