// -------------------------------------------------------------------------------
// <copyright file="BaseApplicationOptions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.CommandLine;

using Mono.Options;

/// <summary>
/// The instance options.
/// </summary>
public class BaseApplicationOptions : IOptionsProvider
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseApplicationOptions"/> class.
    /// </summary>
    public BaseApplicationOptions()
    {
        // The Constants shim is obsolete, but its OptionSets remain the canonical switch
        // definitions (-i/--instance, -c/--constants) used to render help text.
#pragma warning disable CS0618 // Type or member is obsolete
        this.OptionSet = [.. Constants.InstanceArgs, .. Constants.ConstantsFileArgs];
#pragma warning restore CS0618
    }

    /// <inheritdoc/>
    public OptionSet OptionSet { get; }
}