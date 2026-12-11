// -------------------------------------------------------------------------------
// <copyright file="IMvcRouteMapping.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.Mvc;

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
    /// <returns>The mapped route's convention builder (for owner metadata tagging); may be
    /// <see langword="null"/>. Ignoring the return stays source-compatible with the pre-P5
    /// <c>void</c> signature.</returns>
    Microsoft.AspNetCore.Builder.IEndpointConventionBuilder? Map(IEndpointRouteBuilder endpoints);
}