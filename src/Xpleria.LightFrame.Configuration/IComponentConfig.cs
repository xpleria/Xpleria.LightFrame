// -------------------------------------------------------------------------------
// <copyright file="IComponentConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

using System;

/// <summary>
/// The self-description of one component's configuration: where its section lives, which strongly
/// typed settings it binds, and what the framework may do with the file. A config is stateless
/// metadata with a parameterless constructor — it must never carry mutable state or constructor
/// dependencies, because it is materialized at compose time, before the container is built.
/// </summary>
public interface IComponentConfig
{
    /// <summary>
    /// Gets the component's relative path under the configuration root, without extension — the
    /// format's extension (<c>.json</c>) is appended. Several components may share one path;
    /// each owns its own <see cref="SectionName"/>.
    /// </summary>
    string RelativePath { get; }

    /// <summary>
    /// Gets the configuration section this component owns inside the file at
    /// <see cref="RelativePath"/>.
    /// </summary>
    string SectionName { get; }

    /// <summary>
    /// Gets the strongly typed settings this component binds to.
    /// </summary>
    Type SettingsType { get; }

    /// <summary>
    /// Creates the default settings instance, written when the section is missing.
    /// </summary>
    /// <returns>A new default instance of <see cref="SettingsType"/>.</returns>
    object CreateDefaultInstance();

    /// <summary>
    /// Gets the file format. Part of the file identity: the same relative path with different
    /// formats are different files.
    /// </summary>
    ConfigFileFormat Format { get; }

    /// <summary>
    /// Gets a value indicating whether the file is watched for changes (<c>IOptionsMonitor</c>
    /// reload). When <see langword="false"/>, consumers get the <c>IOptions</c> snapshot only.
    /// </summary>
    bool ReloadOnChange { get; }

    /// <summary>
    /// Gets a value indicating whether the settings hub may write this component's section.
    /// Being on the write path is a privilege: the default is <see langword="false"/> and
    /// components opt in explicitly.
    /// </summary>
    bool UserEditable { get; }

    /// <summary>
    /// Gets the optional fully qualified manifest-resource name of this component config's
    /// hand-authored JSON Schema. The resource is read from the assembly containing the config's
    /// implementation. A missing resource is omitted from schema discovery.
    /// </summary>
    string? SchemaResourceName => null;
}
