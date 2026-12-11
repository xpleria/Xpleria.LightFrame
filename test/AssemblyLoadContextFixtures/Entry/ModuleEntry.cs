// -------------------------------------------------------------------------------
// <copyright file="ModuleEntry.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.ALCFixture.Entry;

using System.Reflection;
using Xpleria.LightFrame.ALCFixture.Dependency;

/// <summary>An entry assembly that references a dependency kept outside the host's probing path.</summary>
public static class ModuleEntry
{
    /// <summary>Invokes the private dependency so the CLR must resolve it through this load context.</summary>
    public static string GetDependencyValue() => DependencyMarker.Value;

    /// <summary>Returns the resolved dependency assembly for load-context assertions.</summary>
    public static Assembly GetDependencyAssembly() => typeof(DependencyMarker).Assembly;
}
