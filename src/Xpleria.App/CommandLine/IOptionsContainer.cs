// -------------------------------------------------------------------------------
// <copyright file="IOptionsContainer.cs" company="Xpleria.com">
//   Copyright (c) 2024 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.App.CommandLine;

using Mono.Options;

/// <summary>
/// An interface for options container. <seealso cref="Mono.Options.OptionSet"/>
/// </summary>
public interface IOptionsContainer
{
    /// <summary>
    /// Gets the option set.
    /// </summary>
    OptionSet OptionSet { get; }
}
