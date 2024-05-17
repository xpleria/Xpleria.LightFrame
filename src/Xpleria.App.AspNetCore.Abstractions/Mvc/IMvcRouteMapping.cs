// -------------------------------------------------------------------------------
// <copyright file="IMvcRouteMapping.cs" company="Xpleria.com">
//   Copyright (c) 2024 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.App.AspNetCore.Mvc;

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

    /// <summary>
    /// Maps the MVC route in the given <see cref="IEndpointRouteBuilder"/> object.
    /// </summary>
    /// <param name="endpoints">The <see cref="IEndpointRouteBuilder"/> to be configured.</param>
    void Map(IEndpointRouteBuilder endpoints);
}