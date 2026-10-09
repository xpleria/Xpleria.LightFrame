// -------------------------------------------------------------------------------
// <copyright file="ApplicationService.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using Xpleria.LightFrame.Service;

/// <summary>
/// A service class for the application with default settings.
/// </summary>
// IDisposable comes from GenericService; re-declaring it on the derived class breaks the dispose
// pattern rule (S3881).
public class ApplicationService : GenericService<ConsoleApplication>, IService<ConsoleApplication>
{
}