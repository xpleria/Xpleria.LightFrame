// -------------------------------------------------------------------------------
// <copyright file="ApplicationService.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using System;
    using Xpleria.App.Service;

    /// <summary>
    /// A service class for the application with default settings.
    /// </summary>
    public class ApplicationService : GenericService<ConsoleApplication>, IService<ConsoleApplication>, IDisposable
    {
    }
}
