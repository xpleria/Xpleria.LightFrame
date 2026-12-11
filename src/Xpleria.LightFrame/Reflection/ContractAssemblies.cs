// -------------------------------------------------------------------------------
// <copyright file="ContractAssemblies.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Reflection;

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

/// <summary>
/// Classifies assemblies by their role in load-context unification. The names listed here are
/// the contracts the host and every module/plugin implement against; a second, private copy of
/// any of them would make <c>IModule</c>/<c>IServiceCollection</c>/<c>ILogger</c> distinct
/// <see cref="Type"/> objects and silently break registration and resolution. They are always
/// unified with the host's copy (a load context defers them to the default context), and the
/// scanner never loads or reflects over them again.
/// </summary>
/// <remarks>
/// The list is deliberately tight — see <c>docs/upgrade/02-Dependency-Injection.md</c> §2.2.C:
/// blanket-routing every <c>Microsoft.*</c> name to the host would stop a plugin from using its
/// own copy of a package the host does not ship. Only the exact contract set is unified; the
/// <c>System.*</c>/<c>Microsoft.*</c> prefix rule applies only to the base-directory scan, where
/// it keeps the scanner from loading and reflecting over framework assemblies that are already
/// resident in the default load context.
/// </remarks>
internal static class ContractAssemblies
{
    /// <summary>
    /// The simple names of the assemblies that must always be unified with the host's copy.
    /// </summary>
    private static readonly HashSet<string> ContractNames = new(StringComparer.OrdinalIgnoreCase)
    {
        // The host itself and its element contracts.
        "Xpleria.LightFrame",
        "Xpleria.LightFrame.Abstractions",

        // The Microsoft.Extensions.* abstraction packages the host and modules both implement
        // against (DI abstractions, configuration abstractions, logging abstractions, options,
        // hosting abstractions, and the primitives package they share).
        "Microsoft.Extensions.DependencyInjection.Abstractions",
        "Microsoft.Extensions.Configuration.Abstractions",
        "Microsoft.Extensions.Logging.Abstractions",
        "Microsoft.Extensions.Options",
        "Microsoft.Extensions.Hosting.Abstractions",
        "Microsoft.Extensions.Primitives",
    };

    /// <summary>
    /// Reads the simple name of the assembly at the given path without loading it.
    /// </summary>
    /// <param name="assemblyPath">The full path of the assembly file.</param>
    /// <returns>The simple name, or <see langword="null"/> when the file is not a readable assembly (the loader reports that).</returns>
    public static string? TryGetSimpleName(string assemblyPath)
    {
        try
        {
            return AssemblyName.GetAssemblyName(assemblyPath).Name;
        }
        catch (BadImageFormatException)
        {
            // Not a managed assembly (placeholder, native library, corrupt file). Let the
            // loader attempt it and report the failure, rather than hiding it here.
            return null;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            // Invalid path characters or an empty string.
            return null;
        }
    }

    /// <summary>
    /// Determines whether the assembly with the given simple name is a contract assembly.
    /// </summary>
    /// <param name="simpleName">The assembly's simple name.</param>
    /// <returns><see langword="true"/> when the assembly must be unified with the host's copy.</returns>
    public static bool Contains(string simpleName)
    {
        return simpleName is not null && ContractNames.Contains(simpleName);
    }

    /// <summary>
    /// Determines whether the simple name belongs to a framework assembly
    /// (<c>System.*</c>/<c>Microsoft.*</c>). Used only by the base-directory scan.
    /// </summary>
    /// <param name="simpleName">The assembly's simple name.</param>
    /// <returns><see langword="true"/> when the assembly is a framework assembly.</returns>
    public static bool IsFrameworkAssembly(string simpleName)
    {
        return simpleName.StartsWith("System.", StringComparison.OrdinalIgnoreCase)
            || simpleName.Equals("System", StringComparison.OrdinalIgnoreCase)
            || simpleName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Determines whether the file at the given path must be skipped by an assembly scan: either
    /// it is a contract assembly (never loaded a second time, anywhere), or it is a framework
    /// assembly in the base directory (deferred to the default load context instead of being
    /// loaded and reflected over).
    /// </summary>
    /// <param name="assemblyPath">The full path of the assembly file.</param>
    /// <param name="deferFrameworkAssemblies">Whether the <c>System.*</c>/<c>Microsoft.*</c> prefix rule applies (base-directory scan only).</param>
    /// <returns><see langword="true"/> when the file must not be loaded or reflected over.</returns>
    public static bool ShouldSkip(string assemblyPath, bool deferFrameworkAssemblies)
    {
        var simpleName = TryGetSimpleName(assemblyPath);
        if (simpleName is null)
        {
            return false;
        }

        if (ContractNames.Contains(simpleName))
        {
            return true;
        }

        return deferFrameworkAssemblies && IsFrameworkAssembly(simpleName);
    }
}
