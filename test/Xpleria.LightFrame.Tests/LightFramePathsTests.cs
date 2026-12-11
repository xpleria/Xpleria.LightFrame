// -------------------------------------------------------------------------------
// <copyright file="LightFramePathsTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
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

    /// <summary>
    /// Tests that an empty configured base resolves to an absolute path under the working directory, so
    /// the config folder no longer depends on a relative path.
    /// </summary>
    [Fact]
    public void ConfigFolderBasePath_EmptyBase_ResolvesUnderWorkingDirectory()
    {
        var workingDirectory = Directory.GetCurrentDirectory();
        var paths = new LightFramePaths(new ConfigurationManager { ["LightFrame:Instance"] = "inst" });

        Assert.Equal(Path.GetFullPath(workingDirectory), paths.ConfigFolderBasePath);
        Assert.Equal(Path.Combine(workingDirectory, paths.ConfigFolderName, "inst"), paths.ConfigFolderPath);
    }

    /// <summary>
    /// Tests that a relative configured base is combined with the working directory and normalized.
    /// </summary>
    [Fact]
    public void ConfigFolderBasePath_RelativeBase_CombinedWithWorkingDirectory()
    {
        var relative = Path.Combine("lf-relative", "state");
        var paths = new LightFramePaths(new ConfigurationManager { ["LightFrame:ConfigFolderBasePath"] = relative });

        Assert.Equal(Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relative)), paths.ConfigFolderBasePath);
    }

    /// <summary>
    /// Tests that an absolute configured base is used unchanged.
    /// </summary>
    [Fact]
    public void ConfigFolderBasePath_AbsoluteBase_IsUnchanged()
    {
        var absolute = Path.Combine(Path.GetTempPath(), "lf-absolute-base");
        var paths = new LightFramePaths(new ConfigurationManager { ["LightFrame:ConfigFolderBasePath"] = absolute });

        Assert.Equal(absolute, paths.ConfigFolderBasePath);
    }

    /// <summary>
    /// Tests that the host <c>contentRoot</c> setting is the base for an empty and for a relative configured value.
    /// </summary>
    [Fact]
    public void ConfigFolderBasePath_ContentRootSetting_WinsOverWorkingDirectory()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), "lf-content-root");

        var empty = new LightFramePaths(new ConfigurationManager { [HostDefaults.ContentRootKey] = contentRoot });
        Assert.Equal(Path.GetFullPath(contentRoot), empty.ConfigFolderBasePath);

        var relative = new LightFramePaths(new ConfigurationManager
        {
            [HostDefaults.ContentRootKey] = contentRoot,
            ["LightFrame:ConfigFolderBasePath"] = "state",
        });
        Assert.Equal(Path.GetFullPath(Path.Combine(contentRoot, "state")), relative.ConfigFolderBasePath);
    }

    /// <summary>
    /// Tests that a Windows service started in the system directory resolves against the executable folder,
    /// ignoring case and a trailing separator on the working directory.
    /// </summary>
    [Fact]
    public void ResolveConfigFolderBasePath_WindowsSystemDirectory_UsesBaseDirectory()
    {
        var temp = Path.GetTempPath();
        var systemDirectory = Path.Combine(temp, "Windows", "System32");
        var executableDirectory = Path.Combine(temp, "Apps", "Service");
        var workingDirectory = systemDirectory.ToUpperInvariant() + Path.DirectorySeparatorChar;

        var actual = ContentRootResolver.ResolveConfigFolderBasePath(string.Empty, null, workingDirectory, systemDirectory, executableDirectory, isWindows: true);

        Assert.Equal(executableDirectory, actual);
    }

    /// <summary>
    /// Tests that the system-directory rule applies only on Windows.
    /// </summary>
    [Fact]
    public void ResolveConfigFolderBasePath_SystemDirectoryOffWindows_UsesWorkingDirectory()
    {
        var temp = Path.GetTempPath();
        var systemDirectory = Path.Combine(temp, "System32");

        var actual = ContentRootResolver.ResolveConfigFolderBasePath(string.Empty, null, systemDirectory, systemDirectory, Path.Combine(temp, "Apps"), isWindows: false);

        Assert.Equal(Path.GetFullPath(systemDirectory), actual);
    }

    /// <summary>
    /// Tests that a working directory other than the system directory is used on Windows.
    /// </summary>
    [Fact]
    public void ResolveConfigFolderBasePath_OtherWorkingDirectoryOnWindows_UsesWorkingDirectory()
    {
        var temp = Path.GetTempPath();
        var workingDirectory = Path.Combine(temp, "work");

        var actual = ContentRootResolver.ResolveConfigFolderBasePath(string.Empty, null, workingDirectory, Path.Combine(temp, "System32"), Path.Combine(temp, "Apps"), isWindows: true);

        Assert.Equal(workingDirectory, actual);
    }

    /// <summary>
    /// Tests that the <c>contentRoot</c> setting takes precedence over the system-directory rule.
    /// </summary>
    [Fact]
    public void ResolveConfigFolderBasePath_ContentRoot_WinsOverSystemDirectoryRule()
    {
        var temp = Path.GetTempPath();
        var systemDirectory = Path.Combine(temp, "System32");
        var contentRoot = Path.Combine(temp, "content");

        var actual = ContentRootResolver.ResolveConfigFolderBasePath("state", contentRoot, systemDirectory, systemDirectory, Path.Combine(temp, "Apps"), isWindows: true);

        Assert.Equal(Path.GetFullPath(Path.Combine(contentRoot, "state")), actual);
    }

    /// <summary>
    /// Tests that a fully qualified configured base ignores the content root, the working directory and the system-directory rule.
    /// </summary>
    [Fact]
    public void ResolveConfigFolderBasePath_AbsoluteBase_IgnoresEveryOtherInput()
    {
        var temp = Path.GetTempPath();
        var absolute = Path.Combine(temp, "absolute");
        var systemDirectory = Path.Combine(temp, "System32");

        var actual = ContentRootResolver.ResolveConfigFolderBasePath(absolute, Path.Combine(temp, "content"), systemDirectory, systemDirectory, Path.Combine(temp, "Apps"), isWindows: true);

        Assert.Equal(absolute, actual);
    }
}
