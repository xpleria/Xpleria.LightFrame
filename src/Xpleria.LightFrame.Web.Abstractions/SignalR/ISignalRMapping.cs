// -------------------------------------------------------------------------------
// <copyright file="ISignalRMapping.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.SignalR;

using Microsoft.AspNetCore.Routing;

/// <summary>
/// The interface for mapping a SignalR route.
/// </summary>
public interface ISignalRMapping
{
    /// <summary>
    /// Sets the mapping in the <see cref="IEndpointRouteBuilder"/> object.
    /// </summary>
    /// <param name="endpoints">The <see cref="IEndpointRouteBuilder"/> to be configured.</param>
    void Map(IEndpointRouteBuilder endpoints);
}