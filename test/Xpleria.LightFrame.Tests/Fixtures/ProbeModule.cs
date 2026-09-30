// -------------------------------------------------------------------------------
// <copyright file="ProbeModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using Mono.Options;
using Xpleria.LightFrame.Enums;

/// <summary>
/// A probe module. Assembly scanning registers whatever concrete <see cref="IModule"/>
/// types it finds, so the scanner tests need a real, discoverable type to assert against.
/// </summary>
public sealed class ProbeModule : BaseFirstClassElement, IModule
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProbeModule"/> class.
    /// </summary>
    public ProbeModule()
        : base(nameof(ProbeModule), ComponentType.Module)
    {
    }

    /// <inheritdoc/>
    public OptionSet CommandLineOptions { get; } = new OptionSet();
}
