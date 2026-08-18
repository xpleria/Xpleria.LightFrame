// -------------------------------------------------------------------------------
// <copyright file="IWebModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using Xpleria.LightFrame.Web.Settings;

/// <summary>
/// The interface for an Application Module.
/// </summary>
public interface IWebModule : IModule
{
    /// <summary>
    /// Gets the ASP Net Core settings of the component.
    /// </summary>
    IWebSettings WebSettings { get; }
}