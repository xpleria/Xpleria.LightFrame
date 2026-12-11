// -------------------------------------------------------------------------------
// <copyright file="ConfigRoot.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

using System;
using System.IO;

/// <summary>
/// The default <see cref="IConfigRoot"/>: an absolute, normalized path supplied by the host.
/// </summary>
public sealed class ConfigRoot : IConfigRoot
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigRoot"/> class.
    /// </summary>
    /// <param name="path">The configuration root folder. A relative path is resolved against the
    /// current working directory.</param>
    public ConfigRoot(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        this.RootPath = Path.GetFullPath(path);
    }

    /// <inheritdoc/>
    public string RootPath { get; }
}
