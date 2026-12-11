// -------------------------------------------------------------------------------
// <copyright file="IConfigRoot.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

/// <summary>
/// The host-owned configuration root: the single absolute folder under which every component
/// config file lives. The host resolves it (command line / environment / appsettings) before the
/// DI container is built; components never see or construct absolute paths — they declare a
/// <see cref="IComponentConfig.RelativePath"/> under this root.
/// </summary>
public interface IConfigRoot
{
    /// <summary>
    /// Gets the full path of the configuration root folder.
    /// </summary>
    string RootPath { get; }
}
