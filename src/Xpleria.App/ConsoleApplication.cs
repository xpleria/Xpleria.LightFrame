// -------------------------------------------------------------------------------
// <copyright file="ConsoleApplication.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using Lamar;
    using Microsoft.Extensions.Logging;
    using Xpleria.App.Service;

    /// <summary>
    /// The class for a console application.
    /// </summary>
    public class ConsoleApplication : BaseApplication
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ConsoleApplication"/> class.
        /// </summary>
        /// <param name="container">The application-wide IoC container.</param>
        /// <param name="applicationStartupConfig">The startup configuration of the application.</param>
        /// <param name="logger">The logging service.</param>
        public ConsoleApplication(IContainer container, IApplicationStartupConfig applicationStartupConfig, ILogger<BaseApplication> logger)
            : base(container, applicationStartupConfig, logger)
        {
        }
    }
}
