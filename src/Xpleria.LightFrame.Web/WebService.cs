// -------------------------------------------------------------------------------
// <copyright file="WebService.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Web.DependencyInjection;
using Xpleria.LightFrame.Service;

/// <summary>
/// A service class for the application with default settings.
/// </summary>
public class WebService : GenericService<WebApplication>, IService<WebApplication>, IDisposable
{
    /// <inheritdoc/>
    protected override void AddLogging(IServiceCollection services) => DefaultWebConfiguration.AddLogging(services);
}