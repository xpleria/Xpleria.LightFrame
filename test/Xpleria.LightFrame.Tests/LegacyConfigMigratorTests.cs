// -------------------------------------------------------------------------------
// <copyright file="LegacyConfigMigratorTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using System.Text.Json.Nodes;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Tests for the one-time legacy store migrator: matching by full name (case/version tolerant),
/// defaults merged under migrated values, unmatched keys reported, <c>.migrated</c> rename, and
/// idempotent re-runs. The fixture store is built from the real legacy shape — a <c>list</c>
/// object keyed by assembly-qualified name — because every checked-in example store is empty.
/// </summary>
public sealed class LegacyConfigMigratorTests : IDisposable
{
    private static readonly string LegacyKey =
        "xpleria.lightframe.tests.fixtures.migratedsettings, xpleria.lightframe.tests, version=9.9.9.9, culture=neutral, publickeytoken=null";

    private readonly string rootPath;
    private readonly string legacyStorePath;
    private readonly LegacyConfigMigrator migrator;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LegacyConfigMigratorTests"/> class, creating a
    /// throwaway config root per test.
    /// </summary>
    public LegacyConfigMigratorTests()
    {
        this.rootPath = Path.Combine(Path.GetTempPath(), "lf-migrate-" + Guid.NewGuid().ToString("N"));
        this.legacyStorePath = Path.Combine(this.rootPath, "legacy", "user-settings.json");
        this.migrator = new LegacyConfigMigrator(new ConfigLifecycleManager(new ConfigRoot(this.rootPath)));
    }

    /// <summary>
    /// Tests that a legacy entry matched by full name (first char lower-cased, version tail
    /// ignored) is merged over the section defaults, and the store is renamed.
    /// </summary>
    [Fact]
    public void Migrate_MatchesByFullName_MergesOverDefaults_RenamesStore()
    {
        this.WriteLegacyStore("{\"list\":{\"" + LegacyKey + "\":{\"configParameter\":\"from-legacy\"}}}");

        var result = this.migrator.Migrate([new MigratedUserConfig()], this.legacyStorePath);

        Assert.True(result.Migrated);
        Assert.Equal(1, result.MigratedEntries);
        Assert.Empty(result.UnmatchedKeys);
        Assert.Empty(result.SectionErrors);

        var document = JsonNode.Parse(File.ReadAllText(this.TargetPath))!.AsObject();
        Assert.Equal("from-legacy", document["Migrated"]!["configParameter"]!.GetValue<string>());
        Assert.Equal("another value", document["Migrated"]!["anotherParameter"]!.GetValue<string>());

        Assert.False(File.Exists(this.legacyStorePath));
        Assert.True(File.Exists(this.legacyStorePath + ".migrated"));
        Assert.Equal(this.legacyStorePath + ".migrated", result.LegacyBackupPath);
    }

    /// <summary>
    /// Tests that legacy keys no component claims are reported, not dropped silently.
    /// </summary>
    [Fact]
    public void Migrate_ReportsUnmatchedKeys()
    {
        this.WriteLegacyStore("{\"list\":{\"" + LegacyKey + "\":{\"configParameter\":\"from-legacy\"},\"xpleria.unknown.config, other, version=1.0.0.0\":{}}}");

        var result = this.migrator.Migrate([new MigratedUserConfig()], this.legacyStorePath);

        Assert.Equal(["xpleria.unknown.config, other, version=1.0.0.0"], result.UnmatchedKeys);
        Assert.True(result.Migrated);
    }

    /// <summary>
    /// Tests that a PARTIAL migration (an unmatched key) keeps the legacy store in place: its
    /// remaining entries are still read there by the legacy model, and renaming would silently
    /// empty the settings of components not on IComponentConfig yet (JsonConfig treats a missing
    /// file as an empty store).
    /// </summary>
    [Fact]
    public void Migrate_PartialMatch_KeepsStoreForTheLegacyModel()
    {
        this.WriteLegacyStore("{\"list\":{\"" + LegacyKey + "\":{\"configParameter\":\"from-legacy\"},\"xpleria.unknown.config, other, version=1.0.0.0\":{}}}");

        var result = this.migrator.Migrate([new MigratedUserConfig()], this.legacyStorePath);

        Assert.True(result.Migrated);
        Assert.NotEmpty(result.UnmatchedKeys);
        Assert.Null(result.LegacyBackupPath);
        Assert.True(File.Exists(this.legacyStorePath));
        Assert.False(File.Exists(this.legacyStorePath + ".migrated"));
    }

    /// <summary>
    /// Tests that a legacy value that does not bind to the settings type is reported and nothing
    /// is written — and that the store is not renamed when nothing migrated.
    /// </summary>
    [Fact]
    public void Migrate_UnbindableValue_ReportedAndStoreKept()
    {
        this.WriteLegacyStore("{\"list\":{\"" + LegacyKey + "\":{\"configParameter\":123}}}");

        var result = this.migrator.Migrate([new MigratedUserConfig()], this.legacyStorePath);

        Assert.False(result.Migrated);
        Assert.Equal(0, result.MigratedEntries);
        Assert.NotEmpty(result.SectionErrors);
        Assert.False(File.Exists(this.legacyStorePath + ".migrated"));
        Assert.True(File.Exists(this.legacyStorePath));
    }

    /// <summary>
    /// Tests that a re-run after a successful migration is a no-op (the store was renamed).
    /// </summary>
    [Fact]
    public void Migrate_Rerun_AfterSuccess_IsNoOp()
    {
        this.WriteLegacyStore("{\"list\":{\"" + LegacyKey + "\":{\"configParameter\":\"from-legacy\"}}}");
        _ = this.migrator.Migrate([new MigratedUserConfig()], this.legacyStorePath);

        var result = this.migrator.Migrate([new MigratedUserConfig()], this.legacyStorePath);

        Assert.False(result.LegacyFileFound);
        Assert.False(result.Migrated);
        Assert.Equal(0, result.MigratedEntries);

        var document = JsonNode.Parse(File.ReadAllText(this.TargetPath))!.AsObject();
        Assert.Equal("from-legacy", document["Migrated"]!["configParameter"]!.GetValue<string>());
    }

    /// <summary>
    /// Tests that a missing legacy store is a no-op.
    /// </summary>
    [Fact]
    public void Migrate_MissingStore_IsNoOp()
    {
        var result = this.migrator.Migrate([new MigratedUserConfig()], this.legacyStorePath);

        Assert.False(result.LegacyFileFound);
        Assert.False(result.Migrated);
        Assert.False(File.Exists(this.TargetPath), "A no-op run must not create target files.");
    }

    /// <summary>
    /// Tests that an unreadable legacy store is left in place and reported.
    /// </summary>
    [Fact]
    public void Migrate_UnreadableStore_KeptAndReported()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(this.legacyStorePath)!);
        File.WriteAllText(this.legacyStorePath, "{ not json");

        var result = this.migrator.Migrate([new MigratedUserConfig()], this.legacyStorePath);

        Assert.False(result.Migrated);
        Assert.True(result.LegacyFileFound);
        Assert.NotNull(result.Error);
        Assert.True(File.Exists(this.legacyStorePath));
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    private string TargetPath => Path.Combine(this.rootPath, "legacy", "migrated.json");

    /// <summary>
    /// Writes a fixture legacy store with the real shape.
    /// </summary>
    /// <param name="storeJson">The store document.</param>
    private void WriteLegacyStore(string storeJson)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(this.legacyStorePath)!);
        File.WriteAllText(this.legacyStorePath, storeJson);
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
