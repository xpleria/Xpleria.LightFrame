// -------------------------------------------------------------------------------
// <copyright file="DefaultAssemblySource.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Reflection;

using System.Reflection;

/// <summary>
/// The production <see cref="IAssemblySource"/>. Loads discovered assemblies into the
/// default load context via <see cref="Assembly.LoadFrom(string)"/>, which is the
/// behaviour assembly scanning has always had.
/// </summary>
public sealed class DefaultAssemblySource : IAssemblySource
{
    /// <summary>
    /// Gets the shared instance. The type is stateless, so a single instance is sufficient.
    /// </summary>
    public static DefaultAssemblySource Instance { get; } = new();

    /// <inheritdoc/>
    public Assembly LoadFrom(string assemblyPath)
    {
        return Assembly.LoadFrom(assemblyPath);
    }
}