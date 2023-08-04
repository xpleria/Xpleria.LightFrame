// -------------------------------------------------------------------------------
// <copyright file="InstanceOptions.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.App.CommandLine;

using AutoMapper.Internal;
using Mono.Options;
using Xpleria.App.Config;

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
        this.OptionSet = new OptionSet();
        ConstantsInternal.InstanceArgs.ForAll(option => this.OptionSet.Add(option));
        ConstantsInternal.ConstantsFileArgs.ForAll(option => this.OptionSet.Add(option));
    }

    /// <inheritdoc/>
    public OptionSet OptionSet { get; }
}
