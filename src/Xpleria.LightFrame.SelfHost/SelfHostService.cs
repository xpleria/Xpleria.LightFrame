// -------------------------------------------------------------------------------
// <copyright file="SelfHostService.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost;

using System;
using Xpleria.LightFrame.SelfHost.Config;
using Xpleria.LightFrame.Service;

/// <summary>
/// A service class for the application with default settings.
/// </summary>
public class SelfHostService : GenericSelfHostService<SelfHostApplication, SelfHostDevConfig>, IService<SelfHostApplication>, IDisposable
{
}