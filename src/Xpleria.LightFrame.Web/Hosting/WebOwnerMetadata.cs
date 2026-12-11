// -------------------------------------------------------------------------------
// <copyright file="WebOwnerMetadata.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.Hosting;

using System;

/// <summary>
/// Endpoint metadata carrying the owner (the web module or web plugin that mapped the endpoint).
/// The <see cref="WebOwnerGateMiddleware"/> reads it off the matched endpoint and returns 404 when
/// the owner is disabled — one gate for every endpoint kind (hubs, minimal endpoints, SPA index
/// routes) without remapping; MVC conventional routes and static mounts are gated by the owner's
/// base href instead.
/// </summary>
/// <param name="ownerName">The owner's full type name, as registered in the <see cref="WebOwnerRegistry"/>.</param>
public sealed class WebOwnerMetadata(string ownerName)
{
    /// <summary>
    /// Gets the owner's full type name, as registered in the <see cref="WebOwnerRegistry"/>.
    /// </summary>
    public string OwnerName { get; } = ownerName;
}
