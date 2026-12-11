// -------------------------------------------------------------------------------
// <copyright file="IService`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Service;

using Xpleria.LightFrame;

/// <summary>
/// An interface for a service.
/// </summary>
/// <typeparam name="TApplication">The type of application.</typeparam>
public interface IService<out TApplication> : IService
    where TApplication : IApplication
{
    /// <summary>
    /// Gets the application object.
    /// </summary>
    TApplication? Application { get; }
}