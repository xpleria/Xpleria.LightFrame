// -------------------------------------------------------------------------------
// <copyright file="ServiceInfo.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Service
{
    using System.Diagnostics;

    /// <summary>
    /// A class that holds the service information.
    /// </summary>
    public class ServiceInfo : IServiceInfo
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="BaseApplication"/> class
        /// </summary>
        public ServiceInfo()
        {
            this.Description = Process.GetCurrentProcess().ProcessName;
            this.DisplayName = Process.GetCurrentProcess().ProcessName;
            this.Name = Process.GetCurrentProcess().ProcessName;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="BaseApplication"/> class
        /// </summary>
        /// <param name="description">The description of the service.</param>
        /// <param name="displayName">The display name of the service.</param>
        /// <param name="name">The name of the service.</param>
        public ServiceInfo(string description, string displayName, string name)
        {
            this.Description = description;
            this.DisplayName = displayName;
            this.Name = name;
        }

        /// <inheritdoc/>
        public string Description { get; set; }

        /// <inheritdoc/>
        public string DisplayName { get; set; }

        /// <inheritdoc/>
        public string Name { get; set; }

        /// <summary>
        /// Gets the default service info object for the process.
        /// </summary>
        /// <returns>Returns the default service info object for the process.</returns>
        public static ServiceInfo Default() => new ();
    }
}
