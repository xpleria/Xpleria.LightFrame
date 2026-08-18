// -------------------------------------------------------------------------------
// <copyright file="TopshelfOptions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.CommandLine;

using Mono.Options;

/// <summary>
/// The topshelf options.
/// </summary>
public class TopshelfOptions : IOptionsContainer
{
    /// <inheritdoc/>
    public OptionSet OptionSet => ServiceFactory.TopshelfArgs;
}