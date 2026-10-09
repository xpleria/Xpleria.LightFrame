// -------------------------------------------------------------------------------
// <copyright file="ConstantsTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System.IO;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Config;
using Xunit;

// These tests deliberately exercise the obsolete Constants shim to pin its compatibility
// behaviour; the framework itself no longer reads it.
#pragma warning disable CS0618 // Type or member is obsolete

/// <summary>
/// Tests for the <see cref="Constants"/> class to ensure initialization behavior.
/// </summary>
/// <remarks>
/// Mutates the static <see cref="Constants"/> state, so it shares the
/// <see cref="ConstantsCollection"/> with <see cref="ModuleScannerTests"/>; xUnit parallelizes by
/// collection and the two would otherwise race.
/// </remarks>
[Collection(ConstantsCollection.Name)]
public class ConstantsTests
{
    /// <summary>
    /// Tests that the static properties of the <see cref="Constants"/> class are populated from a "constants.json" file when it exists.
    /// </summary>
    [Fact]
    public void Constants_StaticProperties_ArePopulatedFromConstantsJson()
    {
        // Arrange
        var cwd = Directory.GetCurrentDirectory();
        var constantsPath = Path.Combine(cwd, "constants.json");
        var fromJson = "FromJsonModules";
        var json = $"{{\"modulesFolderPath\":\"{fromJson}\"}}";

        try
        {
            File.WriteAllText(constantsPath, json);

            // Act - ensure clean state and initialize explicitly with the test file
            Constants.ResetForTests();
            Constants.Initialize(ConstantsInitializer.LoadFromFile(constantsPath));
            var modulesPath = Constants.ModulesFolderPath;

            // Assert
            Assert.Equal(fromJson, modulesPath);
        }
        finally
        {
            try
            {
                File.Delete(constantsPath);
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// Tests that the static properties of the <see cref="Constants"/> class return default values when no "constants.json" file is provided.
    /// </summary>
    [Fact]
    public void Constants_StaticProperties_DefaultWhenNoConstantsJson()
    {
        // Arrange
        Constants.ResetForTests();

        // Act
        Constants.Initialize(null);
        var modulesPath = Constants.ModulesFolderPath;

        // Assert
        Assert.Equal("Modules", modulesPath);
    }

    /// <summary>
    /// Tests that the static properties of the <see cref="Constants"/> class are populated from a constants.json file
    /// when the file path is supplied via command-line arguments.
    /// </summary>
    [Fact]
    public void Constants_StaticProperties_PopulatedWhenPassedViaArgs()
    {
        // Arrange
        var cwd = Directory.GetCurrentDirectory();
        var constantsPath = Path.Combine(cwd, "constants_args.json");
        var fromJson = "FromArgsModules";
        var json = $"{{\"modulesFolderPath\":\"{fromJson}\"}}";

        try
        {
            File.WriteAllText(constantsPath, json);

            // Act - ensure clean state and initialize with args pointing to the test file
            Constants.ResetForTests();
            var arg = $"--constants={constantsPath}";
            Constants.Initialize(ConstantsInitializer.CreateFromArgs([arg]));
            var modulesPath = Constants.ModulesFolderPath;

            // Assert
            Assert.Equal(fromJson, modulesPath);
        }
        finally
        {
            try
            {
                File.Delete(constantsPath);
            }
            catch
            {
            }
        }
    }
}