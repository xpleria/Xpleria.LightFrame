// -------------------------------------------------------------------------------
// <copyright file="IServiceInfo.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Service
{
    /// <summary>
    /// An interface for service information.
    /// </summary>
    public interface IServiceInfo
    {
        /// <summary>
        /// Gets or sets the description of the service.
        /// </summary>
        string Description { get; set; }

        /// <summary>
        /// Gets or sets the display name of the service.
        /// </summary>
        string DisplayName { get; set; }

        /// <summary>
        /// Gets or sets the name of the service.
        /// </summary>
        string Name { get; set; }
    }
}
