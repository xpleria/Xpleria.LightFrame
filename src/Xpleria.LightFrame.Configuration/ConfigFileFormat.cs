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
public enum ConfigFileFormat
{
    /// <summary>
    /// JSON, via System.Text.Json. The only format implemented by the framework. The enum is
    /// the public extension point for additional formats; no other format is currently available.
    /// Reassess the extension contract before the first stable release.
    /// </summary>
    Json,
}
