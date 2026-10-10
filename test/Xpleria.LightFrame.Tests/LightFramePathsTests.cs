// -------------------------------------------------------------------------------
// <copyright file="LightFramePathsTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using Microsoft.Extensions.Configuration;
using Xunit;

/// <summary>
/// Tests the instance-name validation on the paths resolution: the instance name becomes a path
/// segment in both the single-instance lock file and the config folder, so an unsanitized value
/// (e.g. <c>--instance=../x</c>) must fail fast instead of escaping both.
/// </summary>
public sealed class LightFramePathsTests
{
    /// <summary>
    /// Tests that a configured instance name with path separators fails fast.
    /// </summary>
    [Theory]
    [InlineData("../evil")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("..")]
    [InlineData("with space")]
    [InlineData("with:colon")]
    public void Instance_InvalidName_FailsFast(string instanceName)
    {
        var paths = new LightFramePaths(new ConfigurationManager { ["LightFrame:Instance"] = instanceName });

        Assert.Throws<InvalidOperationException>(() => paths.Instance);
        Assert.Throws<InvalidOperationException>(() => paths.InstanceFolderName);
    }

    /// <summary>
    /// Tests that the legal shape — 1–64 characters of letters, digits, dots, underscores and
    /// dashes, and not exactly <c>..</c> — is accepted unchanged.
    /// </summary>
    [Theory]
    [InlineData("default")]
    [InlineData("App-01.v2_x")]
    [InlineData("a")]
    public void Instance_ValidName_Accepted(string instanceName)
    {
        var paths = new LightFramePaths(new ConfigurationManager { ["LightFrame:Instance"] = instanceName });

        Assert.Equal(instanceName, paths.Instance);
        Assert.Equal(instanceName, paths.InstanceFolderName);
    }

    /// <summary>
    /// Tests that an over-long name (65+ characters) fails fast.
    /// </summary>
    [Fact]
    public void Instance_TooLongName_FailsFast()
    {
        var paths = new LightFramePaths(new ConfigurationManager { ["LightFrame:Instance"] = new string('a', 65) });

        Assert.Throws<InvalidOperationException>(() => paths.Instance);
    }

    /// <summary>
    /// Tests that the empty resolved value (no instance configured, no default) stays legal — it
    /// is how the framework composes paths without an instance folder.
    /// </summary>
    [Fact]
    public void InstanceFolderName_EmptyResolved_Passes()
    {
        var paths = new LightFramePaths(new ConfigurationManager());

        Assert.Empty(paths.InstanceFolderName);
    }
}
