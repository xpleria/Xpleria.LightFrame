// -------------------------------------------------------------------------------
// <copyright file="IAssemblySource.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Reflection;

using System.Reflection;

/// <summary>
/// Resolves an assembly for a discovered file path. This is the single seam through which
/// assembly scanning loads types, so the set of paths a scan walks can be asserted
/// without depending on which assemblies happen to be loadable from those paths.
/// </summary>
public interface IAssemblySource
{
    /// <summary>
    /// Loads the assembly at the given path.
    /// </summary>
    /// <param name="assemblyPath">The full path of the assembly file.</param>
    /// <returns>The loaded assembly.</returns>
    Assembly LoadFrom(string assemblyPath);
}