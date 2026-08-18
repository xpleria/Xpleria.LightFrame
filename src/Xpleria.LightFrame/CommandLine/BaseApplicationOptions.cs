// -------------------------------------------------------------------------------
// <copyright file="BaseApplicationOptions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.CommandLine;

using Mono.Options;
using Xpleria.LightFrame.Config;

/// <summary>
/// The instance options.
/// </summary>
public class BaseApplicationOptions : IOptionsContainer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseApplicationOptions"/> class.
    /// </summary>
    public BaseApplicationOptions()
    {
        this.OptionSet = [.. ConstantsInternal.InstanceArgs, .. ConstantsInternal.ConstantsFileArgs];
    }

    /// <inheritdoc/>
    public OptionSet OptionSet { get; }
}