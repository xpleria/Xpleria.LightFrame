// -------------------------------------------------------------------------------
// <copyright file="PartiallyLoadableAssembly.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Linq;
using System.Reflection;

/// <summary>
/// A fabricated <see cref="Assembly"/> whose <see cref="GetTypes"/> throws
/// <see cref="ReflectionTypeLoadException"/> with holes — the loadable types it was constructed
/// with plus a <see langword="null"/> for each type that failed to load. This is the shape the
/// scanner must isolate: the types that did load must still register, and the failure must not
/// escape the scan.
/// </summary>
/// <remarks>
/// <see cref="Assembly"/> is subclassable (protected constructor, virtual members) precisely so
/// tooling can fake it; nothing here loads real metadata.
/// </remarks>
public sealed class PartiallyLoadableAssembly(params Type[] loadableTypes) : Assembly
{
    /// <inheritdoc/>
    public override Type[] GetTypes()
    {
        // Two failing types (null holes) between the loadable ones: the loadable types must
        // survive. The nulls are deliberate — NRT is not enforced at runtime.
        var types = new Type[loadableTypes.Length + 2];
        types[0] = null!;
        types[^1] = null!;
        for (var i = 0; i < loadableTypes.Length; i++)
        {
            types[i + 1] = loadableTypes[i];
        }

        throw new ReflectionTypeLoadException(
            types,
            [new MissingMethodException("type failed to load")]);
    }
}
