// -------------------------------------------------------------------------------
// <copyright file="DefaultAssemblySource.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Reflection;

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;

/// <summary>
/// The production <see cref="IAssemblySource"/>. Assemblies in the base directory load into the
/// default load context exactly as before; assemblies under <c>Modules/</c> load into a
/// collectible, folder-scoped <see cref="ModuleLoadContext"/> whose dependency probing replaces
/// the global <c>AppDomain.AssemblyResolve</c> hook.
/// </summary>
public sealed class DefaultAssemblySource : IAssemblySource
{
    private readonly ConcurrentDictionary<string, ModuleLoadContext> contextsByDirectory = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the shared instance. Instances carry a per-directory load-context cache, so one
    /// instance per process is expected (the framework uses <see cref="Instance"/>).
    /// </summary>
    public static DefaultAssemblySource Instance { get; } = new();

    /// <inheritdoc/>
    public Assembly LoadFrom(string assemblyPath)
    {
        var fullPath = Path.GetFullPath(assemblyPath);
        var directory = Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(fullPath) ?? string.Empty);

        // Base-directory assemblies are the application's own; load them into the default
        // context, which is the behaviour assembly scanning has always had there. The separator
        // must be trimmed on BOTH sides: AppContext.BaseDirectory ends with a directory
        // separator and GetDirectoryName's result does not — without trimming, the comparison
        // never matched and every base-directory assembly loaded into a collectible
        // ModuleLoadContext, where the framework's non-contract assemblies (Web, SelfHost, ...)
        // existed a second time and cross-context JIT signature matching failed with a bogus
        // MissingMethodException.
        if (string.Equals(directory, Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase))
        {
            return Assembly.LoadFrom(assemblyPath);
        }

        // Everything under Modules/ gets a folder-scoped context: all of a module's (or plugin's)
        // assemblies share one context, so their references to each other resolve inside it and
        // their dependencies probe the module's own Dependencies folder.
        var context = this.contextsByDirectory.GetOrAdd(
            directory,
            static d => new ModuleLoadContext(d));
        return context.LoadFromAssemblyPath(fullPath);
    }
}
