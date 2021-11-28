// -------------------------------------------------------------------------------
// <copyright file="IService`1.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Service
{
    using Xpleria.App;

    /// <summary>
    /// An interface for a service.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    public interface IService<TApplication> : IService
        where TApplication : IApplication
    {
        /// <summary>
        /// Gets the application object.
        /// </summary>
        TApplication? Application { get; }
    }
}
