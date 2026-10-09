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
    /// JSON, via System.Text.Json. The only format implemented by the framework.
    /// </summary>
    Json,

    /// <summary>
    /// YAML. Reserved for the optional <c>Xpleria.LightFrame.Configuration.Yaml</c> extension;
    /// declaring it fails fast at compose with a clear message.
    /// </summary>
    Yaml,
}
