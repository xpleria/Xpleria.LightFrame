// -------------------------------------------------------------------------------
// <copyright file="SelfHostService.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using System;
    using Xpleria.App.AspNetCore.Config;
    using Xpleria.App.Service;

    /// <summary>
    /// A service class for the application with default settings.
    /// </summary>
    public class SelfHostService : GenericSelfHostService<SelfHostApplication, SelfHostDevConfig>, IService<SelfHostApplication>, IDisposable
    {
    }
}
