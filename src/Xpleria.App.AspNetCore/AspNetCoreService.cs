// -------------------------------------------------------------------------------
// <copyright file="AspNetCoreService.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using Lamar;
    using System;
    using Xpleria.App.AspNetCore.DependencyInjection;
    using Xpleria.App.Service;

    /// <summary>
    /// A service class for the application with default settings.
    /// </summary>
    public class AspNetCoreService : GenericService<AspNetCoreApplication>, IService<AspNetCoreApplication>, IDisposable
    {
        /// <inheritdoc/>
        protected override void AddLogging(ServiceRegistry services) => DefaultAspNetCoreConfiguration.AddLogging(services);
    }
}
