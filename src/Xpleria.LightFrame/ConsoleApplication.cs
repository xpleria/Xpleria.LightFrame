// -------------------------------------------------------------------------------
// <copyright file="ConsoleApplication.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Service;

/// <summary>
/// The class for a console application.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ConsoleApplication"/> class.
/// </remarks>
/// <param name="serviceProvider">The application-wide service provider.</param>
/// <param name="applicationStartupConfig">The startup configuration of the application.</param>
/// <param name="logger">The logging service.</param>
public class ConsoleApplication(IServiceProvider serviceProvider, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger) : BaseApplication(serviceProvider, applicationStartupConfig, logger)
{
}