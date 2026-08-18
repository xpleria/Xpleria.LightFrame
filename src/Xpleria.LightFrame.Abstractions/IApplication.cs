// -------------------------------------------------------------------------------
// <copyright file="IApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

/// <summary>
/// An interface that defines an Application object.
/// </summary>
public interface IApplication : IComponent
{
    /// <summary>
    /// Blocks the calling thread until initialization is complete.
    /// </summary>
    void WaitForInitialization();
}