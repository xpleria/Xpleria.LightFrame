// -------------------------------------------------------------------------------
// <copyright file="ModuleLoadContext.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Reflection;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

/// <summary>
/// A collectible load context for a module or plugin folder. Dependency resolution is scoped to
/// the context instead of global: contract assemblies are unified with the host's copy, anything
/// already loaded anywhere in the process is preferred, the default load context is tried next,
/// and only then the module's own folder and its <c>Dependencies</c> folder are probed. This
/// replaces the global <c>AppDomain.AssemblyResolve</c> hook, which was process-wide and
/// machine-dependent (its DEBUG path probed <c>~/.nuget/packages</c>).
/// </summary>
/// <remarks>
/// The context is per folder, not per assembly: all of a module's assemblies share one context,
/// so their references to each other resolve inside it. It does not use
/// <see cref="System.Runtime.Loader.AssemblyDependencyResolver"/> because that needs a
/// <c>.deps.json</c> next to the entry assembly, which LightFrame's flat
/// <c>Modules/{module}/Dependencies</c> layout does not have — the probing is explicit instead.
///
/// The context is <see cref="AssemblyLoadContext.IsCollectible"/>, so a future runtime plugin
/// reload can call <see cref="AssemblyLoadContext.Unload"/>; until something actually holds
/// lifetime control over these contexts they behave as ordinary, long-lived load contexts.
/// </remarks>
public class ModuleLoadContext : AssemblyLoadContext
{
    /// <summary>
    /// Probes a folder for the named assembly, loading it into <b>this</b> context. Matches the
    /// simple name against <c>{name}.dll</c> (the framework's flat deployment layout). Internal
    /// for tests.
    /// </summary>
    internal Assembly? ProbeFolder(string folder, string simpleName)
    {
        var candidate = Path.Combine(folder, simpleName + ".dll");
        if (!File.Exists(candidate))
        {
            return null;
        }

        // Verify the file really is the named assembly before binding to it.
        if (!string.Equals(AssemblyName.GetAssemblyName(candidate).Name, simpleName, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return this.LoadFromAssemblyPath(candidate);
    }

    private readonly string dependenciesFolder;

    private readonly string moduleFolder;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleLoadContext"/> class.
    /// </summary>
    /// <param name="moduleFolder">The folder whose assemblies this context loads (a <c>Modules/{module}</c> or <c>Modules/{module}/{plugin}</c> folder).</param>
    /// <param name="dependenciesFolderName">The name of the folder holding the module's dependencies. Defaults to <c>Dependencies</c>.</param>
    public ModuleLoadContext(string moduleFolder, string? dependenciesFolderName = null)
        : base(name: "LightFrame-" + Path.GetFileName(Path.TrimEndingDirectorySeparator(moduleFolder)), isCollectible: true)
    {
        if (string.IsNullOrEmpty(moduleFolder))
        {
            throw new ArgumentException("Module folder cannot be null or empty.", nameof(moduleFolder));
        }

        this.moduleFolder = moduleFolder;
        this.dependenciesFolder = Path.Combine(moduleFolder, dependenciesFolderName ?? "Dependencies");
    }

    /// <inheritdoc/>
    protected override Assembly? Load(AssemblyName? assemblyName)
    {
        var simpleName = assemblyName?.Name;
        if (simpleName is null)
        {
            return null;
        }

        // 1. Contract assemblies always come from the host. Returning null lets the default
        //    context satisfy the bind; loading a private copy would make the module's IModule,
        //    IServiceCollection, ILogger etc. distinct Type objects and silently break
        //    registration and resolution.
        if (ContractAssemblies.Contains(simpleName))
        {
            return null;
        }

        // 2. Prefer what the DEFAULT context has already loaded (framework and host-shipped
        //    packages). Only default-context assemblies qualify: an assembly loaded into another
        //    module's collectible context is that module's PRIVATE dependency — handing it out
        //    would give this module the wrong copy (wrong version, wrong state) and couple two
        //    modules' lifetimes.
        var loaded = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a =>
                string.Equals(a.GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase)
                && AssemblyLoadContext.GetLoadContext(a) == AssemblyLoadContext.Default);
        if (loaded is not null)
        {
            return loaded;
        }

        // 3. Try the default load context (the application's own probing: base directory plus
        //    .deps.json). Do not blanket-route every System.* / Microsoft.* name here, but do
        //    let the default context provide anything it actually ships — a module that depends
        //    on a package the host ships gets the host's copy; a module that ships its own
        //    version falls through to 4.
        try
        {
            return Default.LoadFromAssemblyName(assemblyName!);
        }
        catch (FileNotFoundException)
        {
            // Not in the default context — fall through to the module's own folders.
        }
        catch (FileLoadException)
        {
            // The default context found the file but could not load it — fall through and let
            // the module's own copy (possibly a different version) satisfy the bind.
        }

        // 4. Fall back to the module's own folder, then its Dependencies folder. This is the
        //    scoped replacement for the old global AssemblyResolve hook and its ~/.nuget/packages
        //    probe: a module's dependencies must live next to it.
        return this.ProbeFolder(this.moduleFolder, simpleName) ?? this.ProbeFolder(this.dependenciesFolder, simpleName);
    }
}
