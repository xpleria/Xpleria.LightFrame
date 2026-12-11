// -------------------------------------------------------------------------------
// <copyright file="WebOwnerRegistry.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.Hosting;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The registry of the web pipeline's owners — the web module and its loaded web plugins — with
/// each owner's base href and a live <c>enabled</c> probe (the plugin's <c>IPlugin.IsEnabled</c>).
/// Mappings are static; <b>availability is dynamic</b>: <c>DisableAsync</c> never unmaps an
/// endpoint, the <see cref="WebOwnerGateMiddleware"/> answers 404 for a disabled owner's routes,
/// and <c>EnableAsync</c> restores them without a pipeline rebuild.
/// </summary>
public sealed class WebOwnerRegistry
{
    private sealed record OwnerEntry(string BaseHref, Func<bool> IsEnabled);

    private readonly ConcurrentDictionary<string, OwnerEntry> owners = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Registers an owner. Called at the pipeline moment for the module and each loaded,
    /// non-conflicted web plugin (conflicted plugins are never mapped, so they never register).
    /// </summary>
    /// <param name="ownerName">The owner's full type name (the same name the endpoint metadata carries).</param>
    /// <param name="baseHref">The owner's base href (its static-asset request path prefix), possibly empty.</param>
    /// <param name="isEnabled">A live probe of the owner's enabled state.</param>
    public void Add(string ownerName, string baseHref, Func<bool> isEnabled) =>
        this.owners[ownerName] = new OwnerEntry(baseHref, isEnabled);

    /// <summary>
    /// Gets a value indicating whether the named owner is registered and disabled.
    /// </summary>
    /// <param name="ownerName">The owner's full type name.</param>
    /// <returns><see langword="true"/> when the owner is registered and currently disabled.</returns>
    public bool IsDisabled(string ownerName) =>
        this.owners.TryGetValue(ownerName, out var entry) && !entry.IsEnabled();

    /// <summary>
    /// Gets a value indicating whether the request path is the base href or a slash-delimited
    /// descendant of a <b>disabled</b> owner — the gate for static-asset mounts and conventional
    /// MVC routes, which carry no endpoint owner metadata.
    /// </summary>
    /// <param name="requestPath">The request path.</param>
    /// <returns><see langword="true"/> when the path belongs to a disabled owner.</returns>
    public bool IsPathDisabled(string requestPath) =>
        this.owners.Values.Any(entry =>
            !string.IsNullOrWhiteSpace(entry.BaseHref)
            && !entry.IsEnabled()
            && IsAtOrBelowBaseHref(requestPath, entry.BaseHref));

    private static bool IsAtOrBelowBaseHref(string requestPath, string baseHref)
    {
        // A trailing slash does not change which path segment the owner controls. Keep the root
        // href special: it owns every absolute request path, as the original prefix check did.
        var normalizedBaseHref = baseHref.TrimEnd('/');
        if (normalizedBaseHref.Length == 0)
        {
            return requestPath.StartsWith("/", StringComparison.OrdinalIgnoreCase);
        }

        var normalizedRequestPath = requestPath.TrimEnd('/');
        return string.Equals(normalizedRequestPath, normalizedBaseHref, StringComparison.OrdinalIgnoreCase)
            || (normalizedRequestPath.Length > normalizedBaseHref.Length
                && normalizedRequestPath.StartsWith(normalizedBaseHref, StringComparison.OrdinalIgnoreCase)
                && normalizedRequestPath[normalizedBaseHref.Length] == '/');
    }
}
