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
    private readonly string? schemaResourceName;

    private readonly bool userEditable;

    /// <summary>
    /// Initializes a schema-less, user-editable probe config for assembly scanning.
    /// </summary>
    public ProbeComponentConfig()
        : this(null, true)
    {
    }

    /// <summary>
    /// Initializes a probe config with an optional embedded schema resource name and editability.
    /// </summary>
    /// <param name="schemaResourceName">The manifest resource name, or <see langword="null"/> when no schema is declared.</param>
    /// <param name="userEditable">Whether the settings hub may write these settings.</param>
    public ProbeComponentConfig(string? schemaResourceName, bool userEditable = true)
    {
        this.schemaResourceName = schemaResourceName;
        this.userEditable = userEditable;
    }
    /// <inheritdoc/>
    public override string RelativePath => "probe/probe-settings";

    /// <inheritdoc/>
    public override string SectionName => "ProbeSettings";

    /// <inheritdoc/>
    public override string? SchemaResourceName => this.schemaResourceName;

    /// <inheritdoc/>
    public override bool ReloadOnChange => true;

    /// <inheritdoc/>
    public override bool UserEditable => this.userEditable;
}
