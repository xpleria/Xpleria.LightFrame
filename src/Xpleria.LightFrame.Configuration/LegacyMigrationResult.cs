// -------------------------------------------------------------------------------
// <copyright file="LegacyMigrationResult.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

using System.Collections.Generic;

/// <summary>
/// The outcome of one run of the legacy store migrator.
/// </summary>
/// <param name="Migrated">Whether any legacy entry was written into the new per-component files.</param>
/// <param name="LegacyFileFound">Whether the legacy store file existed at all (<see langword="false"/>
/// makes the whole run a no-op — the migrator is idempotent via the <c>.migrated</c> rename).</param>
/// <param name="MigratedEntries">How many legacy entries were merged into new sections.</param>
/// <param name="UnmatchedKeys">The legacy keys no component claimed; reported, never dropped silently.</param>
/// <param name="SectionErrors">Per-section failures (a merged value that does not bind to the
/// settings type stays out of the file and is reported here).</param>
/// <param name="LegacyBackupPath">The renamed legacy file, when at least one entry migrated.</param>
/// <param name="Error">The reason the migration could not run, when the store was unreadable.</param>
public sealed record LegacyMigrationResult(
    bool Migrated,
    bool LegacyFileFound,
    int MigratedEntries,
    IReadOnlyList<string> UnmatchedKeys,
    IReadOnlyList<string> SectionErrors,
    string? LegacyBackupPath,
    string? Error)
{
    /// <summary>
    /// Creates the result for a run that found no legacy store file: a no-op.
    /// </summary>
    /// <param name="legacyStorePath">The path that was checked.</param>
    /// <returns>A no-op <see cref="LegacyMigrationResult"/>.</returns>
    public static LegacyMigrationResult NoLegacyFile(string legacyStorePath) => new(
        Migrated: false,
        LegacyFileFound: false,
        MigratedEntries: 0,
        UnmatchedKeys: [],
        SectionErrors: [],
        LegacyBackupPath: null,
        Error: null);
}
