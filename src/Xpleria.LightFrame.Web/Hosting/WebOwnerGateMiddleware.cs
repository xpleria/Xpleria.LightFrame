// -------------------------------------------------------------------------------
// <copyright file="WebOwnerGateMiddleware.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.Hosting;

using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

/// <summary>
/// The owner gate: one middleware, registered immediately after <c>UseRouting</c>, that returns
/// <b>404</b> for a disabled owner's requests. Matched endpoints (hubs, minimal endpoints, SPA
/// index routes) are decided by their <see cref="WebOwnerMetadata"/>; everything else (static
/// mounts, conventional MVC routes) by the disabled owners' base-href prefixes. Open SignalR
/// connections persist until the client reconnects — the gate applies to new connections only
/// (the soft-disable behaviour, stated deliberately: no per-owner connection registry, no
/// connection aborts).
/// </summary>
/// <param name="next">The next middleware in the pipeline.</param>
public sealed class WebOwnerGateMiddleware(RequestDelegate next)
{
    /// <summary>
    /// Invokes the gate: 404 when the matched endpoint's owner — or the request path's owning
    /// prefix — is disabled; otherwise the rest of the pipeline runs unchanged.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="registry">The owner registry.</param>
    /// <returns>The pipeline task.</returns>
    public async Task InvokeAsync(HttpContext context, WebOwnerRegistry registry)
    {
        var endpoint = context.GetEndpoint();
        var owner = endpoint?.Metadata.GetMetadata<WebOwnerMetadata>();
        if (owner is not null)
        {
            if (registry.IsDisabled(owner.OwnerName))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }
        else if (registry.IsPathDisabled(context.Request.Path.Value ?? string.Empty))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context).ConfigureAwait(false);
    }
}
