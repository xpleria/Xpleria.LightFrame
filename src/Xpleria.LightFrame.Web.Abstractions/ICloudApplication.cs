// -------------------------------------------------------------------------------
// <copyright file="ICloudApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

/// <summary>
/// An interface that defines an Application object.
/// </summary>
public interface ICloudApplication : IApplication
{
    /// <summary>
    /// Block the calling thread until shutdown is triggered via Ctrl+C or SIGTERM.
    /// </summary>
    void WaitForShutdown();
}