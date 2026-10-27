// -------------------------------------------------------------------------------
// <copyright file="LegacyConfigMigrator.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;

/// <summary>
/// One-time migrator from the legacy Newtonsoft store model (<c>dev-config.json</c> /
/// <c>user-settings.json</c>, a <c>list</c> object keyed by assembly-qualified config type name)
/// to the per-component files under the <see cref="IConfigRoot"/>. Values are merged over the
/// sections' defaults, unmatched keys are reported (never dropped silently), and the legacy file
/// is renamed to <c>{path}.migrated</c> after a successful run so a rollback stays possible and a
/// re-run is a no-op.
/// </summary>
/// <remarks>
/// Legacy keys are matched by the settings type's <b>full name</b> first (the legacy key's first
/// character was lower-cased and its version/culture tail changes on every release, so both are
/// ignored), then by the key's type-name suffix. A legacy key that survives a type rename never
/// matches — that is exactly the fragility this migrator removes; such keys are reported.
/// </remarks>
public sealed class LegacyConfigMigrator
{
    private readonly ConfigLifecycleManager lifecycle;
    private readonly ILogger<LegacyConfigMigrator>? logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="LegacyConfigMigrator"/> class.
    /// </summary>
    /// <param name="lifecycle">The lifecycle manager owning the new files.</param>
    /// <param name="logger">Optional logger.</param>
    public LegacyConfigMigrator(ConfigLifecycleManager lifecycle, ILogger<LegacyConfigMigrator>? logger = null)
    {
        this.lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
        this.logger = logger;
    }

    /// <summary>
    /// Runs the migration: ensures every component's file exists with defaults, merges matched
    /// legacy entries over them, reports unmatched keys, and renames the legacy store.
    /// </summary>
    /// <param name="configs">The component configs to migrate values for.</param>
    /// <param name="legacyStorePath">The absolute path of the legacy store file.</param>
    /// <returns>The migration outcome.</returns>
    public LegacyMigrationResult Migrate(IReadOnlyList<IComponentConfig> configs, string legacyStorePath)
    {
        ArgumentNullException.ThrowIfNull(configs);
        if (configs.Count == 0)
        {
            throw new ArgumentException("The configs list must not be empty.", nameof(configs));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(legacyStorePath);

        if (!File.Exists(legacyStorePath))
        {
            return LegacyMigrationResult.NoLegacyFile(legacyStorePath);
        }

        // Group the lifecycle pass by (RelativePath, Format), as at compose: several components
        // may share one file.
        foreach (var group in configs.GroupBy(c => $"{c.RelativePath}|{(int)c.Format}", StringComparer.OrdinalIgnoreCase))
        {
            this.lifecycle.EnsureValidConfigFile(group.ToList());
        }

        var (list, readError) = ReadLegacyList(legacyStorePath);
        if (list is null)
        {
            return new LegacyMigrationResult(
                Migrated: false,
                LegacyFileFound: true,
                MigratedEntries: 0,
                UnmatchedKeys: [],
                SectionErrors: [],
                LegacyBackupPath: null,
                Error: readError);
        }

        var (migratedEntries, unmatchedKeys, sectionErrors) = this.MigrateEntries(configs, list);

        string? backupPath = null;
        if (migratedEntries > 0 && unmatchedKeys.Count == 0 && sectionErrors.Count == 0)
        {
            // Rename only on a COMPLETE migration: it makes a re-run a no-op. A PARTIAL
            // migration (unmatched keys, or a section whose merged value failed to bind) keeps
            // the store in place — its remaining entries are still read there by the legacy
            // model (JsonConfig treats a missing file as an empty store), so a rename would
            // silently empty components that are not on IComponentConfig yet. Re-runs of a
            // partial migration re-merge the same values, so they are harmless.
            backupPath = legacyStorePath + ".migrated";
            File.Move(legacyStorePath, backupPath, overwrite: true);
        }

        return new LegacyMigrationResult(
            Migrated: migratedEntries > 0,
            LegacyFileFound: true,
            MigratedEntries: migratedEntries,
            UnmatchedKeys: unmatchedKeys,
            SectionErrors: sectionErrors,
            LegacyBackupPath: backupPath,
            Error: null);
    }

    private static (JsonObject? List, string? Error) ReadLegacyList(string legacyStorePath)
    {
        JsonObject? list;
        try
        {
            list = (JsonNode.Parse(File.ReadAllText(legacyStorePath)) as JsonObject)?["list"] as JsonObject;
        }
        catch (JsonException e)
        {
            // Leave an unreadable legacy store in place untouched; the caller decides what to do.
            return (null, $"The legacy store '{legacyStorePath}' is not a valid JSON document: {e.Message}");
        }

        return list is null
            ? (null, $"The legacy store '{legacyStorePath}' has no 'list' object; its shape is not recognized.")
            : (list, null);
    }

    private (int MigratedEntries, List<string> UnmatchedKeys, List<string> SectionErrors) MigrateEntries(
        IReadOnlyList<IComponentConfig> configs,
        JsonObject list)
    {
        var claimedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sectionErrors = new List<string>();
        var migratedEntries = 0;

        foreach (var config in configs)
        {
            var settingsType = config.SettingsType;
            var matches = list
                .Where(kvp => Matches(kvp.Key, settingsType) && claimedKeys.Add(kvp.Key))
                .ToList();

            foreach (var (key, value) in matches)
            {
                var payload = value?.ToJsonString();
                if (payload is null)
                {
                    continue;
                }

                var result = this.lifecycle.UpdateSection(config, payload);
                if (result.Success)
                {
                    migratedEntries++;
                    this.LogMatched(config, key);
                }
                else
                {
                    sectionErrors.Add($"[{key} -> {config.SectionName}] {result.Error}");
                }
            }
        }

        var unmatchedKeys = list.Select(static kvp => kvp.Key).Where(key => !claimedKeys.Contains(key)).ToList();
        foreach (var key in unmatchedKeys)
        {
            this.LogUnmatched(key);
        }

        return (migratedEntries, unmatchedKeys, sectionErrors);
    }

    private void LogMatched(IComponentConfig config, string key)
    {
        if (this.logger is not null && this.logger.IsEnabled(LogLevel.Information))
        {
            this.logger.LogInformation(
                "Migrated legacy config '{Key}' into '{RelativePath}' section '{Section}'.",
                key,
                config.RelativePath,
                config.SectionName);
        }
    }

    private void LogUnmatched(string key)
    {
        if (this.logger is not null && this.logger.IsEnabled(LogLevel.Warning))
        {
            this.logger.LogWarning(
                "Legacy config key '{Key}' matched no component's settings type; the value was not migrated and stays in the legacy store.",
                key);
        }
    }

    /// <summary>
    /// Matches a legacy key against a settings type: the key's type-name part (before the first
    /// comma) equals the settings type's full name, case-insensitively — the exact step plus the
    /// version/culture-ignoring step of the legacy lookup in one rule.
    /// </summary>
    /// <param name="key">The legacy assembly-qualified key.</param>
    /// <param name="settingsType">The component's settings type.</param>
    /// <returns>Whether the key belongs to the settings type.</returns>
    private static bool Matches(string key, Type settingsType)
    {
        var typeName = settingsType.FullName;
        if (string.IsNullOrEmpty(typeName))
        {
            return false;
        }

        var typePart = key.Split(',')[0];
        return string.Equals(typePart, typeName, StringComparison.OrdinalIgnoreCase);
    }
}
