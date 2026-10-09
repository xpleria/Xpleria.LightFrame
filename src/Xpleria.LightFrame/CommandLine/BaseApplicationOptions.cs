// -------------------------------------------------------------------------------
// <copyright file="BaseApplicationOptions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.CommandLine;

using Mono.Options;

/// <summary>
/// The application's own command line options, used for the help text. These are the canonical
/// switch definitions — the same switches
/// <see cref="DependencyInjection.DefaultConfiguration.BuildConfiguration"/> maps into the
/// <c>LightFrame:*</c> configuration keys.
/// </summary>
public class BaseApplicationOptions : IOptionsProvider
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseApplicationOptions"/> class.
    /// </summary>
    public BaseApplicationOptions()
    {
        this.OptionSet = new OptionSet
        {
            { "i|instance=", "The instance of the application.", _ => { } },
            { "c|constants=", "The path to the constants file to be used.", _ => { } },
        };
    }

    /// <inheritdoc/>
    public OptionSet OptionSet { get; }
}