// -------------------------------------------------------------------------------
// <copyright file="IModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Mono.Options;

/// <summary>
/// The interface for an Application Module.
/// </summary>
public interface IModule : IFirstClassElement, ILoadableElement
{
    /// <summary>
    /// Gets the command line options.
    /// </summary>
    OptionSet CommandLineOptions { get; }
}
