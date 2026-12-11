// -------------------------------------------------------------------------------
// <copyright file="RecordingAssemblySource.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xpleria.LightFrame.Reflection;

/// <summary>
/// An <see cref="IAssemblySource"/> that records the set of paths the scanner attempts to load
/// and serves a canned assembly instead of opening a file.
/// </summary>
/// <remarks>
/// The scan still walks the <em>real</em> file system, so the temporary tree under test must
/// contain placeholder <c>*.dll</c> files; this source never reads them. Serving assemblies from
/// a fixed map (rather than loading the file) also means the tests are immune to assembly
/// identity caching — copying one fixture DLL to several paths would collapse to a single
/// <see cref="Assembly"/> and hide a buggy scan.
/// </remarks>
public sealed class RecordingAssemblySource : IAssemblySource
{
    private readonly Dictionary<string, Assembly> assemblies = new(StringComparer.OrdinalIgnoreCase);

    private readonly Assembly probedAssembly;

    private readonly string probedRoot;

    private readonly Assembly defaultAssembly;

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordingAssemblySource"/> class.
    /// </summary>
    /// <param name="probedAssembly">
    /// The assembly served for paths under <paramref name="probedRoot"/>. It is expected to
    /// contain the probe module/component/plugin types.
    /// </param>
    /// <param name="probedRoot">
    /// The directory whose subtrees serve <paramref name="probedAssembly"/>. Anything outside it
    /// (notably the base-directory scan) serves an assembly containing no probe types, so a
    /// registration can only have come from the tree under test.
    /// </param>
    public RecordingAssemblySource(Assembly probedAssembly, string probedRoot)
    {
        this.probedAssembly = probedAssembly;
        this.probedRoot = probedRoot;
        this.defaultAssembly = typeof(object).Assembly;
    }

    /// <summary>
    /// Gets the full paths the scanner asked this source to load, in the order requested.
    /// </summary>
    public IList<string> AttemptedPaths { get; } = [];

    /// <summary>
    /// Gets the full paths under the probed root that the scanner attempted.
    /// </summary>
    public IEnumerable<string> AttemptedPathsUnderRoot =>
        this.AttemptedPaths.Where(p => IsUnder(p, this.probedRoot));

    /// <summary>
    /// Gets the number of times this source was asked to load <paramref name="assemblyPath"/>.
    /// </summary>
    /// <param name="assemblyPath">The path to count attempts for.</param>
    /// <returns>The number of load attempts.</returns>
    public int AttemptCountFor(string assemblyPath)
    {
        var count = 0;
        foreach (var path in this.AttemptedPaths)
        {
            if (string.Equals(path, assemblyPath, StringComparison.OrdinalIgnoreCase))
            {
                count++;
            }
        }

        return count;
    }

    /// <inheritdoc/>
    public Assembly LoadFrom(string assemblyPath)
    {
        this.AttemptedPaths.Add(assemblyPath);

        if (this.assemblies.TryGetValue(assemblyPath, out var assembly))
        {
            return assembly;
        }

        return IsUnder(assemblyPath, this.probedRoot) ? this.probedAssembly : this.defaultAssembly;
    }

    /// <summary>
    /// Maps a specific path to the assembly this source should serve for it. Paths that are not
    /// mapped fall back to the probed/default behaviour described on the constructor.
    /// </summary>
    /// <param name="assemblyPath">The path the scanner will request.</param>
    /// <param name="assembly">The assembly to serve for that path.</param>
    public void Map(string assemblyPath, Assembly assembly)
    {
        this.assemblies[assemblyPath] = assembly;
    }

    private static bool IsUnder(string path, string root)
    {
        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var normalizedPath = Path.GetFullPath(path);
        return normalizedPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
    }
}