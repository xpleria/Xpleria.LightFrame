// -------------------------------------------------------------------------------
// <copyright file="ScriptedAssemblySource.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Xpleria.LightFrame.Reflection;

/// <summary>
/// An <see cref="IAssemblySource"/> whose per-path behaviour is scripted by the test: each mapped
/// path resolves through a delegate, which may deliberately throw (a broken assembly) or return a
/// fabricated assembly (a partially loadable one). Paths that are attempted but not scripted throw
/// <see cref="FileNotFoundException"/>, so a test fails loudly rather than silently scanning the
/// wrong tree.
/// </summary>
public sealed class ScriptedAssemblySource : IAssemblySource
{
    private readonly Dictionary<string, Func<Assembly>> loaders = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the full paths the scanner asked this source to load, in the order requested.
    /// </summary>
    public IList<string> AttemptedPaths { get; } = [];

    /// <summary>
    /// Scripts the assembly served for a path.
    /// </summary>
    /// <param name="assemblyPath">The path the scanner will request.</param>
    /// <param name="loader">The loader to invoke for that path.</param>
    public void Map(string assemblyPath, Func<Assembly> loader)
    {
        this.loaders[Path.GetFullPath(assemblyPath)] = loader;
    }

    /// <inheritdoc/>
    public Assembly LoadFrom(string assemblyPath)
    {
        this.AttemptedPaths.Add(assemblyPath);

        if (this.loaders.TryGetValue(Path.GetFullPath(assemblyPath), out var loader))
        {
            return loader();
        }

        throw new FileNotFoundException("No scripted loader for the requested path.", assemblyPath);
    }
}
