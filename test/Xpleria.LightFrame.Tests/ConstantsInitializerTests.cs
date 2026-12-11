// -------------------------------------------------------------------------------
// <copyright file="ConstantsInitializerTests.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using Xpleria.LightFrame.Config;
using Xunit;

/// <summary>
/// Pins the constants-file reader after its move from Newtonsoft to System.Text.Json: comments,
/// trailing commas and case-insensitive names are still accepted, and a JSON null still becomes
/// an empty configuration value.
/// </summary>
public sealed class ConstantsInitializerTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), "lf-constants-" + Guid.NewGuid().ToString("N") + ".json");

    /// <summary>
    /// Initializes a new instance of the <see cref="ConstantsInitializerTests"/> class.
    /// </summary>
    public ConstantsInitializerTests()
    {
        File.WriteAllText(this.path, """
            {
              // A comment, which the former JObject.Parse skipped.
              "ConfigFolderName": "Settings",
              "modulesFolderPath": "Mods",
              "instance": null,
            }
            """);
    }

    /// <summary>
    /// Binding a constants file keeps the Newtonsoft-era tolerance.
    /// </summary>
    [Fact]
    public void LoadFromFile_AcceptsCommentsTrailingCommasAndAnyCase()
    {
        var constants = ConstantsInitializer.LoadFromFile(this.path);

        Assert.NotNull(constants);
        Assert.Equal("Settings", constants.ConfigFolderName);
        Assert.Equal("Mods", constants.ModulesFolderPath);
        Assert.Equal("dev-config.json", constants.ApplicationDevConfigFileName);
    }

    /// <summary>
    /// The configuration-key projection maps names case-insensitively and turns a JSON null into
    /// an empty string.
    /// </summary>
    [Fact]
    public void LoadSettingsFromFile_MapsKeysAndNulls()
    {
        var settings = ConstantsInitializer.LoadSettingsFromFile(this.path);

        Assert.NotNull(settings);
        Assert.Equal("Settings", settings["LightFrame:ConfigFolderName"]);
        Assert.Equal("Mods", settings["LightFrame:ModulesFolderPath"]);
        Assert.Equal(string.Empty, settings["LightFrame:Instance"]);
        Assert.Equal(3, settings.Count);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (File.Exists(this.path))
        {
            File.Delete(this.path);
        }
    }
}
