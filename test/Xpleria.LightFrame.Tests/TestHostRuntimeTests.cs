// -------------------------------------------------------------------------------
// <copyright file="TestHostRuntimeTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using Xunit;

/// <summary>
/// Assertions on the runtime the test host itself runs on. The CI runner image
/// (<c>mcr.microsoft.com/dotnet/sdk:10.0</c>) ships only the .NET 10 runtime; the net8 test leg
/// then either fails outright or — with roll-forward configured somewhere — silently runs on a
/// net10 runtime, which would defeat the purpose of the compat-TFM leg. This makes the silent
/// case loud instead.
/// </summary>
public sealed class TestHostRuntimeTests
{
#if NET8_0
    /// <summary>
    /// Tests that the net8 test leg really executes on an .NET 8 runtime.
    /// </summary>
    [Fact]
    public void Net8TestLeg_RunsOnNet8Runtime()
    {
        Assert.Equal(8, Environment.Version.Major);
    }
#endif
}
