// -------------------------------------------------------------------------------
// <copyright file="ConfigLifecycleManagerTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Tests for the file lifecycle manager: create-missing, per-section inspection (absent ≠
/// corrupt), quarantine, and shared-file ownership.
/// </summary>
public sealed class ConfigLifecycleManagerTests : IDisposable
{
    private readonly string rootPath;
    private readonly ConfigLifecycleManager manager;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigLifecycleManagerTests"/> class,
    /// creating a throwaway config root per test.
    /// </summary>
    public ConfigLifecycleManagerTests()
    {
        this.rootPath = Path.Combine(Path.GetTempPath(), "lf-config-" + Guid.NewGuid().ToString("N"));
        this.manager = new ConfigLifecycleManager(new ConfigRoot(this.rootPath));
    }

    /// <summary>
    /// Tests that a missing file is created with every owner's default section.
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_MissingFile_CreatesDefaults()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig(), new TestDevConfig()]);

        Assert.True(File.Exists(path));
        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("Dark", document["UserSettings"]!["theme"]!.GetValue<string>());
        Assert.Equal("default-parameter", document["DevSettings"]!["parameter"]!.GetValue<string>());
    }

    /// <summary>
    /// Tests that an absent section gets defaults with no quarantine — a newly added component is
    /// normal, not corruption — and other sections are preserved.
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_AbsentSection_WritesDefaultsWithoutQuarantine()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);
        File.WriteAllText(path, """{"other":{"a":1}}""");

        this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("Dark", document["UserSettings"]!["theme"]!.GetValue<string>());
        Assert.Equal(1, document["other"]!["a"]!.GetValue<int>());
        Assert.False(File.Exists(path + ".bad.json"), "An absent section must not be quarantined.");
    }

    /// <summary>
    /// Tests that a valid section is left byte-for-byte untouched.
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_ValidSection_IsLeftUntouched()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);
        var original = """{"UserSettings":{"theme":"Light","language":"de-DE"}}""";
        File.WriteAllText(path, original);

        this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        Assert.Equal(original, File.ReadAllText(path));
    }

    /// <summary>
    /// Tests that an unbindable section (present but cannot bind) is quarantined, repaired with
    /// defaults, and the other sections survive.
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_UnbindableSection_QuarantinedAndRepaired()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);
        var corrupted = """{"UserSettings":{"theme":123},"other":{"a":1}}""";
        File.WriteAllText(path, corrupted);

        this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        Assert.True(File.Exists(path + ".bad.json"));
        Assert.Equal(corrupted, File.ReadAllText(path + ".bad.json"));

        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("Dark", document["UserSettings"]!["theme"]!.GetValue<string>());
        Assert.Equal(1, document["other"]!["a"]!.GetValue<int>());
    }

    /// <summary>
    /// Tests that an explicit null section is treated as corruption, preserved, and repaired.
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_ExplicitNullSection_QuarantinedAndRepaired()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);
        var corrupted = """{"UserSettings":null,"other":{"a":1}}""";
        File.WriteAllText(path, corrupted);

        this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        Assert.True(File.Exists(path + ".bad.json"));
        Assert.Equal(corrupted, File.ReadAllText(path + ".bad.json"));

        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("Dark", document["UserSettings"]!["theme"]!.GetValue<string>());
        Assert.Equal(1, document["other"]!["a"]!.GetValue<int>());
    }

    /// <summary>
    /// Tests that multiple unbindable owners sharing one file are all quarantined and repaired while unrelated data survives.
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_MultipleUnbindableOwners_QuarantinesAndRepairsBoth()
    {
        var owners = new Xpleria.LightFrame.Configuration.IComponentConfig[]
        {
            new TestUserConfig(),
            new TestDevConfig(),
        };
        var path = this.manager.EnsureValidConfigFile(owners);
        var corrupted = """{"UserSettings":{"theme":123},"DevSettings":{"parameter":456},"other":{"a":1}}""";
        File.WriteAllText(path, corrupted);

        this.manager.EnsureValidConfigFile(owners);

        Assert.True(File.Exists(path + ".bad.json"));
        Assert.Equal(corrupted, File.ReadAllText(path + ".bad.json"));
        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("Dark", document["UserSettings"]!["theme"]!.GetValue<string>());
        Assert.Equal("en-US", document["UserSettings"]!["language"]!.GetValue<string>());
        Assert.Equal("default-parameter", document["DevSettings"]!["parameter"]!.GetValue<string>());
        Assert.Equal(1, document["other"]!["a"]!.GetValue<int>());
    }

    /// <summary>
    /// Tests that a file which is not a JSON document at all is quarantined whole and fully
    /// regenerated.
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_UnparseableFile_QuarantinedAndRegenerated()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);
        File.WriteAllText(path, "not json { at all");

        this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        Assert.True(File.Exists(path + ".bad.json"));
        Assert.Equal("not json { at all", File.ReadAllText(path + ".bad.json"));
        Assert.False(File.Exists(path + ".tmp"));

        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("Dark", document["UserSettings"]!["theme"]!.GetValue<string>());
    }

    /// <summary>
    /// Tests that several components sharing one relative path own one file with independent
    /// sections (the section is the merge boundary).
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_SharedFile_MultipleOwners_IndependentSections()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig(), new TestDevConfig()]);

        Assert.True(File.Exists(path));
        Assert.False(File.Exists(this.manager.ResolvePath(new TestTagConfig())));
        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal(2, document.Count);
        Assert.Equal("Dark", document["UserSettings"]!["theme"]!.GetValue<string>());
        Assert.Equal("default-parameter", document["DevSettings"]!["parameter"]!.GetValue<string>());
    }

    /// <summary>
    /// Tests that the public format enum exposes only implemented formats.
    /// </summary>
    [Fact]
    public void ConfigFileFormat_ContainsOnlyJsonUntilAnAdditionalFormatIsImplemented()
    {
        Assert.Equal([nameof(ConfigFileFormat.Json)], Enum.GetNames<ConfigFileFormat>());
    }

    /// <summary>
    /// Tests that an unknown format fails fast.
    /// </summary>
    [Fact]
    public void EnsureValidConfigFile_UnknownFormat_FailsFast()
    {
        var invalidConfig = DispatchProxy.Create<IComponentConfig, InlineComponentConfig>();

        var exception = Assert.Throws<NotSupportedException>(() => this.manager.EnsureValidConfigFile([invalidConfig]));
        Assert.Contains("JSON is the only implemented format", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Tests the section classification: absent, valid, and unbindable are told apart.
    /// </summary>
    [Fact]
    public void InspectSection_ClassifiesAbsentValidAndUnbindable()
    {
        var userConfig = new TestUserConfig();
        var document = JsonNode.Parse("""{"UserSettings":{"theme":"Light"},"DevSettings":{"parameter":123}}""")!.AsObject();

        Assert.Equal(ConfigLifecycleManager.SectionState.Valid, ConfigLifecycleManager.InspectSection(document, userConfig));
        Assert.Equal(ConfigLifecycleManager.SectionState.Unbindable, ConfigLifecycleManager.InspectSection(document, new TestDevConfig()));

        var empty = JsonNode.Parse("{}")!.AsObject();
        Assert.Equal(ConfigLifecycleManager.SectionState.Absent, ConfigLifecycleManager.InspectSection(empty, userConfig));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Removes the temp config root.
    /// </summary>
    /// <param name="disposing">Whether the object is being disposed.</param>
    private void Dispose(bool disposing)
    {
        if (this.disposed || !disposing)
        {
            return;
        }

        try
        {
            if (Directory.Exists(this.rootPath))
            {
                Directory.Delete(this.rootPath, recursive: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Best-effort temp-directory cleanup; a remaining file handle must not mask test results.
        }

        this.disposed = true;
    }

    /// <summary>
    /// A runtime-shaped config (a <see cref="DispatchProxy"/> over the interface): deliberately
    /// broken fixtures must never exist as types in a scanned assembly — the spine scan sweeps
    /// the whole test assembly, and an invalid-format fixture there would abort every compose.
    /// </summary>
    private class InlineComponentConfig : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_RelativePath" => "user/user-settings",
            "get_SectionName" => "UserSettings",
            "get_SettingsType" => typeof(TestUserSettings),
            "get_Format" => (ConfigFileFormat)1,
            "get_UserEditable" => false,
            "get_ReloadOnChange" => false,
            _ => null,
        };
    }
}
