// -------------------------------------------------------------------------------
// <copyright file="TopshelfOptions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.CommandLine;

using Mono.Options;
using Xpleria.LightFrame.Topshelf;

/// <summary>
/// The topshelf options.
/// </summary>
public class TopshelfOptions : IOptionsProvider
{
    /// <inheritdoc/>
    public OptionSet OptionSet => ServiceFactory.TopshelfArgs;
}