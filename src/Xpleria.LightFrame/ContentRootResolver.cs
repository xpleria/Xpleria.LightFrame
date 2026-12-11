// -------------------------------------------------------------------------------
// <copyright file="ContentRootResolver.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.IO;

/// <summary>
/// Resolves the absolute base folder that a configured <c>ConfigFolderBasePath</c> is anchored to,
/// so the config folder does not depend on the directory the process happened to start in.
/// </summary>
internal static class ContentRootResolver
{
    /// <summary>
    /// Returns the absolute config folder base path for a configured value.
    /// </summary>
    /// <param name="configuredBase">The configured base path; empty or relative values are anchored.</param>
    /// <param name="contentRoot">The host <c>contentRoot</c> setting, or <see langword="null"/> when unset.</param>
    /// <param name="currentDirectory">The process working directory.</param>
    /// <param name="systemDirectory">The Windows system directory (<see cref="Environment.SystemDirectory"/>).</param>
    /// <param name="baseDirectory">The folder of the executable (<see cref="AppContext.BaseDirectory"/>).</param>
    /// <param name="isWindows">Whether the process runs on Windows.</param>
    /// <returns>
    /// <paramref name="configuredBase"/> unchanged when it is fully qualified; otherwise the
    /// configured value combined with the content root and normalized to a full path.
    /// </returns>
    /// <remarks>
    /// The content root is <paramref name="contentRoot"/> when it is set; otherwise it is chosen
    /// as the .NET Generic Host chooses its default content root (see
    /// <see cref="ResolveDefaultContentRoot"/>).
    /// </remarks>
    internal static string ResolveConfigFolderBasePath(string configuredBase, string? contentRoot, string currentDirectory, string systemDirectory, string baseDirectory, bool isWindows)
    {
        if (Path.IsPathFullyQualified(configuredBase))
        {
            return configuredBase;
        }

        var root = string.IsNullOrEmpty(contentRoot)
            ? ResolveDefaultContentRoot(currentDirectory, systemDirectory, baseDirectory, isWindows)
            : contentRoot;
        return Path.GetFullPath(Path.Combine(root, configuredBase));
    }

    /// <summary>
    /// Returns the default content root, following the Generic Host rule: the working directory, except
    /// on Windows when the working directory is the system directory, where the executable folder is used.
    /// </summary>
    /// <param name="currentDirectory">The process working directory.</param>
    /// <param name="systemDirectory">The Windows system directory.</param>
    /// <param name="baseDirectory">The folder of the executable.</param>
    /// <param name="isWindows">Whether the process runs on Windows.</param>
    /// <returns>The folder that relative paths are anchored to.</returns>
    /// <remarks>
    /// The Windows Service Control Manager starts a service with its working directory set to
    /// <c>C:\Windows\System32</c>. Anchoring <c>Config/</c> there would write application state into the
    /// system folder, which an unelevated service cannot write to. Using the executable folder for that
    /// case is what <c>Microsoft.Extensions.Hosting</c> does for Windows services. The comparison ignores
    /// case and a trailing directory separator.
    /// </remarks>
    internal static string ResolveDefaultContentRoot(string currentDirectory, string systemDirectory, string baseDirectory, bool isWindows)
    {
        if (isWindows && IsSameDirectory(currentDirectory, systemDirectory))
        {
            return baseDirectory;
        }

        return currentDirectory;
    }

    private static bool IsSameDirectory(string left, string right) =>
        string.Equals(Path.TrimEndingDirectorySeparator(left), Path.TrimEndingDirectorySeparator(right), StringComparison.OrdinalIgnoreCase);
}
