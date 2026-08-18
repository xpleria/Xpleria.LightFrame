// -------------------------------------------------------------------------------
// <copyright file="ICloudModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

/// <summary>
/// The interface for an Application Module.
/// </summary>
public interface ICloudModule : IWebModule
{
    /// <summary>
    /// Block the calling thread until shutdown is triggered via Ctrl+C or SIGTERM.
    /// </summary>
    void WaitForShutdown();
}