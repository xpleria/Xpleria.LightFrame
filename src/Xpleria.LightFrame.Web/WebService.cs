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
// IDisposable comes from GenericService; re-declaring it on the derived class breaks the dispose
// pattern rule (S3881).
public class WebService : GenericService<WebApplication>, IService<WebApplication>
{
    /// <inheritdoc/>
    protected override void AddLogging(IServiceCollection services) => DefaultWebConfiguration.AddLogging(services);
}