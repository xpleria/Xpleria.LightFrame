// -------------------------------------------------------------------------------
// <copyright file="ISignalRMapping.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.SignalR
{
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
}