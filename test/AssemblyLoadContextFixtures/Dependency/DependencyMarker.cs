// -------------------------------------------------------------------------------
// <copyright file="DependencyMarker.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.ALCFixture.Dependency;

/// <summary>A private dependency used only by the real module load-context integration test.</summary>
public static class DependencyMarker
{
    /// <summary>Gets a marker value that proves this fixture assembly was invoked.</summary>
    public static string Value => "resolved-through-module-dependencies";
}
