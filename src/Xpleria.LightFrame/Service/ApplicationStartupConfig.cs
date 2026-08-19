// -------------------------------------------------------------------------------
// <copyright file="ApplicationStartupConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Service;

using System.Threading;
using Xpleria.LightFrame.Enums;

/// <summary>
/// An interface for the startup configuration of the application.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ApplicationStartupConfig"/> class.
/// </remarks>
/// <param name="hostingEnvironment">The hosting environment type.</param>
/// <param name="serviceInfo">The service information.</param>
/// <param name="cancellationToken">The cancellation token of the application.</param>
public class ApplicationStartupConfig(HostingEnvironmentType hostingEnvironment, IServiceInfo serviceInfo, CancellationToken cancellationToken) : IApplicationStartupConfig
{
    /// <summary>
    /// Gets the cancellation token of the application.
    /// </summary>
    public CancellationToken CancellationToken { get; } = cancellationToken;

    /// <summary>
    /// Gets the type of the hosting environment.
    /// </summary>
    public HostingEnvironmentType HostingEnvironment { get; } = hostingEnvironment;

    /// <summary>
    /// Gets or sets the service information.
    /// </summary>
    public IServiceInfo ServiceInfo { get; set; } = serviceInfo;
}