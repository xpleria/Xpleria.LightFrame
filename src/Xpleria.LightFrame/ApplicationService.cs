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
public class ApplicationService : GenericService<ConsoleApplication>, IService<ConsoleApplication>, IDisposable
{
}