// -------------------------------------------------------------------------------
// <copyright file="ConfigUpdateTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Tests for the write path: the partial-update merge semantics (objects merge, arrays replace,
/// null is a no-op — the legacy <c>PopulateObject</c> behaviour), validate-before-write, the
/// user-editable privilege, and write serialization.
/// </summary>
public sealed class ConfigUpdateTests : IDisposable
{
    private readonly string rootPath;
    private readonly ConfigLifecycleManager manager;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigUpdateTests"/> class, creating a
    /// throwaway config root per test.
    /// </summary>
    public ConfigUpdateTests()
    {
        this.rootPath = Path.Combine(Path.GetTempPath(), "lf-update-" + Guid.NewGuid().ToString("N"));
        this.manager = new ConfigLifecycleManager(new ConfigRoot(this.rootPath));
    }

    /// <summary>
    /// Tests that a partial payload merges recursively and keeps properties the payload omitted.
    /// </summary>
    [Fact]
    public void UpdateUserSection_MergesObjectsRecursively()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        var result = this.manager.UpdateUserSection(new TestUserConfig(), """{"theme":"Light"}""");

        Assert.True(result.Success, result.Error);
        var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("Light", document["UserSettings"]!["theme"]!.GetValue<string>());
        Assert.Equal("en-US", document["UserSettings"]!["language"]!.GetValue<string>());
    }

    /// <summary>
    /// Tests that a payload array replaces the whole array — no concatenation, no element merge.
    /// </summary>
    [Fact]
    public void UpdateUserSection_ArrayPayload_ReplacesWholeArray()
    {
        var tagConfig = new TestTagConfig();
        this.manager.EnsureValidConfigFile([tagConfig]);

        var result = this.manager.UpdateUserSection(tagConfig, """{"tags":["x","y","z"]}""");

        Assert.True(result.Success, result.Error);
        var document = JsonNode.Parse(File.ReadAllText(this.manager.ResolvePath(tagConfig)))!.AsObject();
        var tags = document["Tags"]!["tags"]!.AsArray();
        Assert.Equal(3, tags.Count);
        Assert.Equal("z", tags[2]!.GetValue<string>());
    }

    /// <summary>
    /// Tests that a <see langword="null"/> payload property is a no-op (the legacy config ignored
    /// nulls) — it must not clear the current value.
    /// </summary>
    [Fact]
    public void UpdateUserSection_NullProperty_IsNoOp()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        var result = this.manager.UpdateUserSection(new TestUserConfig(), """{"theme":null}""");

        Assert.True(result.Success, result.Error);
        Assert.Equal("Dark", JsonNode.Parse(File.ReadAllText(path))!["UserSettings"]!["theme"]!.GetValue<string>());
    }

    /// <summary>
    /// Tests that an empty object payload is a no-op.
    /// </summary>
    [Fact]
    public void UpdateUserSection_EmptyObjectPayload_IsNoOp()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        var result = this.manager.UpdateUserSection(new TestUserConfig(), "{}");

        Assert.True(result.Success, result.Error);
        Assert.Equal("Dark", JsonNode.Parse(File.ReadAllText(path))!["UserSettings"]!["theme"]!.GetValue<string>());
    }

    /// <summary>
    /// Tests that an update that no longer binds to the settings type is rejected in full — no
    /// partial apply, no file write.
    /// </summary>
    [Fact]
    public void UpdateUserSection_TypeMismatch_RejectsWholeUpdate()
    {
        var path = this.manager.EnsureValidConfigFile([new TestUserConfig()]);
        var before = File.ReadAllText(path);

        var result = this.manager.UpdateUserSection(new TestUserConfig(), """{"theme":123}""");

        Assert.False(result.Success);
        Assert.Contains("bind", result.Error, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllText(path));
    }

    /// <summary>
    /// Tests that the write path is a privilege: a non-user-editable (dev) config is rejected
    /// before anything is read or written.
    /// </summary>
    [Fact]
    public void UpdateUserSection_NonUserEditable_Rejected()
    {
        var devConfig = new TestDevConfig();
        this.manager.EnsureValidConfigFile([devConfig]);
        var path = this.manager.ResolvePath(devConfig);
        var before = File.ReadAllText(path);

        var result = this.manager.UpdateUserSection(devConfig, """{"parameter":"changed"}""");

        Assert.False(result.Success);
        Assert.Contains("user-editable", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, File.ReadAllText(path));
    }

    /// <summary>
    /// Tests that a malformed payload is rejected with a structured error, not an exception.
    /// </summary>
    [Fact]
    public void UpdateUserSection_MalformedPayload_Rejected()
    {
        this.manager.EnsureValidConfigFile([new TestUserConfig()]);

        var result = this.manager.UpdateUserSection(new TestUserConfig(), "{not json");

        Assert.False(result.Success);
        Assert.NotNull(result.Error);
    }

    /// <summary>
    /// Tests that concurrent updates to different properties of one section are serialized by the
    /// per-path write lock: every update's value is present in the final file.
    /// </summary>
    [Fact]
    public async Task UpdateUserSection_ConcurrentUpdates_DifferentKeys_AllPersisted()
    {
        var config = new TestUserConfig();
        this.manager.EnsureValidConfigFile([config]);

        var updates = new[]
        {
            """{"theme":"one"}""",
            """{"language":"two"}""",
        };

        await Task.WhenAll(updates.Select(payload => Task.Run(() => this.manager.UpdateUserSection(config, payload)))).ConfigureAwait(true);

        var documentContents = await File.ReadAllTextAsync(this.manager.ResolvePath(config), TestContext.Current.CancellationToken).ConfigureAwait(true);
        var document = JsonNode.Parse(documentContents)!.AsObject();
        Assert.Equal("one", document["UserSettings"]!["theme"]!.GetValue<string>());
        Assert.Equal("two", document["UserSettings"]!["language"]!.GetValue<string>());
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
}
