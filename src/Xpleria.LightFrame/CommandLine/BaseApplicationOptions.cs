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
        this.OptionSet = [.. Constants.InstanceArgs, .. Constants.ConstantsFileArgs];
    }

    /// <inheritdoc/>
    public OptionSet OptionSet { get; }
}