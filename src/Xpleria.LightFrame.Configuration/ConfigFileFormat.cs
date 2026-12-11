// -------------------------------------------------------------------------------
// <copyright file="ConfigFileFormat.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

/// <summary>
/// The serialization format of a component config file. The format is part of a file's identity:
/// the same relative path declared by two components with different formats are two different
/// files and are never merged.
/// </summary>
/// <remarks>
/// Formats are built into LightFrame: a new format is added as a member of this enum together
/// with its full lifecycle (binding, writing, repair and quarantine) in this package. There is no
/// third-party format-provider contract, and an unknown value fails fast (owner decision D2,
/// 2026-12-04).
/// </remarks>
public enum ConfigFileFormat
{
    /// <summary>
    /// JSON, via System.Text.Json. Currently the only format.
    /// </summary>
    Json,
}
