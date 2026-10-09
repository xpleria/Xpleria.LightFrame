// -------------------------------------------------------------------------------
// <copyright file="TopshelfOptions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Topshelf.CommandLine;

using Mono.Options;
using Xpleria.LightFrame.CommandLine;
using Xpleria.LightFrame.Topshelf;

/// <summary>
/// The topshelf options.
/// </summary>
public class TopshelfOptions : IOptionsProvider
{
    /// <inheritdoc/>
    public OptionSet OptionSet
    {
        get
        {
#pragma warning disable CS0618 // Type or member is obsolete: this package is itself the [Obsolete] Topshelf path.
            return ServiceFactory.TopshelfArgs;
#pragma warning restore CS0618
        }
    }
}