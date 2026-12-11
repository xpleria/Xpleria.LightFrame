// -------------------------------------------------------------------------------
// <copyright file="ProductionWebPluginRouteController.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;

namespace Xpleria.LightFrame.Tests;

/// <summary>
/// A controller action reached through the plugin's production MVC route mapping.
/// </summary>
public sealed class ProductionWebPluginRouteController : Controller
{
    /// <summary>
    /// Returns a stable fixture body to prove the MVC route reached this controller.
    /// </summary>
    [HttpGet]
    public IActionResult Index() => this.Content("plugin-route-fixture");
}
