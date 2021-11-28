// -------------------------------------------------------------------------------
// <copyright file="IMvcRouteMapping.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Mvc
{
    using Microsoft.AspNetCore.Routing;

    /// <summary>
    /// The interface for MVC routing information.
    /// </summary>
    public interface IMvcRouteMapping
    {
        /// <summary>
        /// Maps the MVC route in the given <see cref="IRouteBuilder"/> object.
        /// </summary>
        /// <param name="routes">The route builder object.</param>
        void Map(IRouteBuilder routes);

#if NETCOREAPP3_1 || NET6_0
        /// <summary>
        /// Maps the MVC route in the given <see cref="IEndpointRouteBuilder"/> object.
        /// </summary>
        /// <param name="endpoints">The <see cref="IEndpointRouteBuilder"/> to be configured.</param>
        void Map(IEndpointRouteBuilder endpoints);
#endif
    }
}