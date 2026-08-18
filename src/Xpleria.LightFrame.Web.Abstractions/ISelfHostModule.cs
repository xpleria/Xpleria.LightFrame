// -------------------------------------------------------------------------------
// <copyright file="ISelfHostModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using Xpleria.LightFrame.Web.Settings;

/// <summary>
/// The interface for an Application Module.
/// </summary>
public interface ISelfHostModule : IWebModule
{
    /// <summary>
    /// Gets or sets the self host settings.
    /// </summary>
    ISelfHostSettings SelfHostSettings { get; set; }
}