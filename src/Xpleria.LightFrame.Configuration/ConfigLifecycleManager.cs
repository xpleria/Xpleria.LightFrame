// -------------------------------------------------------------------------------
// <copyright file="ConfigLifecycleManager.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// Owns the file lifecycle of component config files under the <see cref="IConfigRoot"/>: creates
/// missing files with defaults, inspects and repairs each owner's section independently, and
/// serializes every write (hub edits and lifecycle repairs alike) through a per-path write lock.
/// </summary>
/// <remarks>
/// <para>
/// Section states — <b>Absent</b> (the section is not in the file at all: a newly added component
/// or an upgrade — normal, defaults written, no quarantine), <b>Valid</b> (present and binds to
/// the settings type — left alone), <b>Unbindable</b> (present but cannot bind — the only genuine
/// corruption: quarantined to <c>{path}.bad{ext}</c> and repaired). When the document itself
/// cannot be parsed, the whole file is quarantined and regenerated.
/// </para>
/// <para>
/// Files are written atomically (temp file + move). The write lock is in-process, keyed by the
/// resolved absolute path; cross-process locking is deliberately not implemented in this phase —
/// a second process on the same root is not a supported deployment for config writes.
/// </para>
/// <para>
/// New files are written in camelCase, matching the legacy <c>JsonSettings</c> convention so
/// migrated values and the settings client keep their wire format; binding is case-insensitive.
/// </para>
/// </remarks>
public sealed class ConfigLifecycleManager
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private static readonly JsonSerializerOptions ValidationOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly IConfigRoot root;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> writeLocksByPath = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigLifecycleManager"/> class.
    /// </summary>
    /// <param name="root">The configuration root all component files live under.</param>
    public ConfigLifecycleManager(IConfigRoot root)
    {
        this.root = root ?? throw new ArgumentNullException(nameof(root));
    }

    /// <summary>
    /// The section-inspection outcome of <see cref="InspectSection"/>. Absent is normal (a newly
    /// added component or an upgrade); only Unbindable is corruption.
    /// </summary>
    internal enum SectionState
    {
        /// <summary>The section is not in the file at all.</summary>
        Absent,

        /// <summary>The section is present and binds to the settings type.</summary>
        Valid,

        /// <summary>The section is present but cannot bind to the settings type.</summary>
        Unbindable,
    }

    /// <summary>
    /// Resolves the absolute file path of a component config under the root.
    /// </summary>
    /// <param name="owner">The component config.</param>
    /// <returns>The absolute path including the format's extension.</returns>
    public string ResolvePath(IComponentConfig owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        EnsureImplementedFormat(owner.Format);
        return Path.Combine(this.root.RootPath, owner.RelativePath + Extension(owner.Format));
    }

    /// <summary>
    /// Ensures the file at the owners' shared <c>(RelativePath, Format)</c> exists and that every
    /// owner's section is present and bindable — creating the file with defaults when missing,
    /// repairing per section when needed, and quarantining when the document (or a section) is
    /// corrupt. One call per distinct <c>(RelativePath, Format)</c> pair, with every component
    /// that shares it.
    /// </summary>
    /// <param name="owners">Every component config sharing the path; the first one's format
    /// decides the file name.</param>
    /// <returns>The resolved absolute path of the file.</returns>
    public string EnsureValidConfigFile(IReadOnlyList<IComponentConfig> owners)
    {
        ArgumentNullException.ThrowIfNull(owners);
        if (owners.Count == 0)
        {
            throw new ArgumentException("The owners list must not be empty.", nameof(owners));
        }

        var path = this.ResolvePath(owners[0]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var gate = this.AcquireLock(path);
        gate.Wait();
        try
        {
            if (!File.Exists(path))
            {
                WriteDefaultsUnlocked(path, owners);
                return path;
            }

            var document = TryParse(path);
            if (document is null)
            {
                // The whole file is unreadable as a config document: quarantine everything, then
                // regenerate every owner's section.
                Quarantine(path, owners[0].Format);
                WriteDefaultsUnlocked(path, owners);
                return path;
            }

            if (RepairOwnerSections(path, document, owners))
            {
                WriteAtomicUnlocked(path, document);
            }

            return path;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// The UI write path: merges a partial payload into the owner's section (objects merge
    /// recursively by property name, arrays replace whole, <see langword="null"/> is a no-op, an
    /// empty object is a no-op), validates the merged section against the settings type, and only
    /// then writes atomically. Rejected updates never touch the file.
    /// </summary>
    /// <param name="owner">The component config; its <see cref="IComponentConfig.UserEditable"/>
    /// must be <see langword="true"/> — the settings hub writes only whitelisted components.</param>
    /// <param name="payloadJson">The partial update payload.</param>
    /// <returns>The outcome; on failure nothing was written.</returns>
    public ConfigUpdateResult UpdateUserSection(IComponentConfig owner, string payloadJson)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!owner.UserEditable)
        {
            return ConfigUpdateResult.Fail(
                $"Component '{owner.SectionName}' is not user-editable; writes to it are rejected by design.");
        }

        return this.UpdateSection(owner, payloadJson);
    }

    /// <summary>
    /// The write path without the <see cref="IComponentConfig.UserEditable"/> gate — for the
    /// framework's own migration, which may write sections the hub never may.
    /// </summary>
    /// <param name="owner">The component config.</param>
    /// <param name="payloadJson">The payload to merge into the section.</param>
    /// <returns>The outcome; on failure nothing was written.</returns>
    public ConfigUpdateResult UpdateSection(IComponentConfig owner, string payloadJson)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var path = this.ResolvePath(owner);

        var gate = this.AcquireLock(path);
        gate.Wait();
        try
        {
            var document = ReadOrCreateDefaultsUnlocked(path, [owner]);
            if (document is null)
            {
                return ConfigUpdateResult.Fail($"The config file '{path}' could not be read as a JSON document.");
            }

            JsonNode? payload;
            try
            {
                payload = JsonNode.Parse(payloadJson);
            }
            catch (JsonException e)
            {
                return ConfigUpdateResult.Fail($"The payload is not valid JSON: {e.Message}");
            }

            // "null" and empty/whitespace payloads are no-ops, mirroring the legacy
            // NullValueHandling.Ignore / empty-PopulateObject behaviour.
            if (payload is null || (payload is JsonValue value && value.GetValueKind() == JsonValueKind.Null))
            {
                return ConfigUpdateResult.Ok();
            }

            var merged = MergeNode(document[owner.SectionName], payload);
            try
            {
                _ = JsonSerializer.Deserialize(merged, owner.SettingsType, ValidationOptions);
            }
            catch (JsonException e)
            {
                // Validate before writing: a merged document that does not bind is rejected in
                // full — no partial apply, no file write.
                return ConfigUpdateResult.Fail(
                    $"The update does not bind to '{owner.SettingsType.FullName}': {e.Message}");
            }

            document[owner.SectionName] = merged;
            WriteAtomicUnlocked(path, document);
            return ConfigUpdateResult.Ok();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Classifies one owner's section inside a parsed document.
    /// </summary>
    /// <param name="document">The parsed file document.</param>
    /// <param name="owner">The owner whose section to inspect.</param>
    /// <returns><see cref="SectionState.Absent"/>, <see cref="SectionState.Valid"/>, or
    /// <see cref="SectionState.Unbindable"/>.</returns>
    internal static SectionState InspectSection(JsonObject document, IComponentConfig owner)
    {
        if (!document.TryGetPropertyValue(owner.SectionName, out var section))
        {
            return SectionState.Absent;
        }

        if (section is null)
        {
            return SectionState.Unbindable;
        }

        try
        {
            _ = JsonSerializer.Deserialize(section, owner.SettingsType, ValidationOptions);
            return SectionState.Valid;
        }
        catch (JsonException)
        {
            return SectionState.Unbindable;
        }
    }

    /// <summary>
    /// Deep-merges an update node into an existing node with the documented semantics: objects
    /// merge recursively by property name; arrays replace the whole array; scalars replace;
    /// <see langword="null"/> in the payload is a no-op; an object update replaces a non-object
    /// section.
    /// </summary>
    /// <param name="existing">The current node (may be <see langword="null"/>).</param>
    /// <param name="update">The payload node.</param>
    /// <returns>The merged node.</returns>
    private static JsonNode? MergeNode(JsonNode? existing, JsonNode update)
    {
        if (update is JsonArray)
        {
            // Arrays replace whole — matches the legacy PopulateObject behaviour the client
            // expects; never element-merged or concatenated.
            return update.DeepClone();
        }

        if (update is not JsonObject updateObject)
        {
            return update.DeepClone();
        }

        var target = existing as JsonObject ?? [];
        foreach (var property in updateObject)
        {
            if (property.Value is null)
            {
                // null in the payload is a no-op (the legacy config ignored nulls); clearing a
                // value requires sending the type's empty/default value.
                continue;
            }

            if (property.Value is JsonObject nestedUpdate)
            {
                target[property.Key] = MergeNode(target[property.Key], nestedUpdate);
            }
            else
            {
                target[property.Key] = property.Value.DeepClone();
            }
        }

        return target;
    }

    /// <summary>
    /// Reads the document at the path, creating (or quarantining and regenerating) defaults when
    /// missing or unparseable. Caller holds the write lock.
    /// </summary>
    /// <param name="path">The absolute file path.</param>
    /// <param name="owners">The owners whose defaults to write.</param>
    /// <returns>The parsed document.</returns>
    private static JsonObject ReadOrCreateDefaultsUnlocked(string path, IReadOnlyList<IComponentConfig> owners)
    {
        if (!File.Exists(path))
        {
            WriteDefaultsUnlocked(path, owners);
            return ReadDocumentOrEmpty(path, owners);
        }

        var document = TryParse(path);
        if (document is null)
        {
            Quarantine(path, owners[0].Format);
            WriteDefaultsUnlocked(path, owners);
            return ReadDocumentOrEmpty(path, owners);
        }

        return document;
    }

    /// <summary>
    /// Reads back the document after a default write; falls back to a freshly built in-memory
    /// document if the read fails.
    /// </summary>
    private static JsonObject ReadDocumentOrEmpty(string path, IReadOnlyList<IComponentConfig> owners)
    {
        var document = TryParse(path);
        if (document is not null)
        {
            return document;
        }

        document = [];
        foreach (var owner in owners)
        {
            WriteSection(document, owner);
        }

        return document;
    }

    private static bool RepairOwnerSections(string path, JsonObject document, IReadOnlyList<IComponentConfig> owners)
    {
        var repaired = false;
        foreach (var owner in owners)
        {
            switch (InspectSection(document, owner))
            {
                case SectionState.Absent:
                    // New component / upgrade: the section is legitimately not written yet.
                    // Defaults, no quarantine.
                    WriteSection(document, owner);
                    repaired = true;
                    break;

                case SectionState.Unbindable:
                    // Present but cannot bind: the only genuine corruption. Preserve the
                    // original for manual recovery, then repair just this section.
                    QuarantineCopy(path, owners[0].Format);
                    WriteSection(document, owner);
                    repaired = true;
                    break;
            }
        }

        return repaired;
    }

    private static void WriteDefaultsUnlocked(string path, IReadOnlyList<IComponentConfig> owners)
    {
        var document = new JsonObject();
        foreach (var owner in owners)
        {
            WriteSection(document, owner);
        }

        WriteAtomicUnlocked(path, document);
    }

    private static void WriteSection(JsonObject document, IComponentConfig owner)
    {
        document[owner.SectionName] = JsonSerializer.SerializeToNode(owner.CreateDefaultInstance(), WriteOptions);
    }

    private static void WriteAtomicUnlocked(string path, JsonNode document)
    {
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, document.ToJsonString(WriteOptions));
        File.Move(tempPath, path, overwrite: true);
    }

    /// <summary>
    /// Moves a whole unparseable file aside, preserving all of its data for manual recovery.
    /// </summary>
    private static void Quarantine(string path, ConfigFileFormat format) => File.Move(path, path + ".bad" + Extension(format), overwrite: true);

    /// <summary>
    /// Copies the file aside before a per-section repair, preserving the corrupted section's
    /// original data.
    /// </summary>
    private static void QuarantineCopy(string path, ConfigFileFormat format) => File.Copy(path, path + ".bad" + Extension(format), overwrite: true);

    private static JsonObject? TryParse(string path)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void EnsureImplementedFormat(ConfigFileFormat format)
    {
        if (format != ConfigFileFormat.Json)
        {
            throw UnsupportedFormatException(format);
        }
    }

    private static string Extension(ConfigFileFormat format) => format switch
    {
        ConfigFileFormat.Json => ".json",
        _ => throw UnsupportedFormatException(format),
    };

    private static NotSupportedException UnsupportedFormatException(ConfigFileFormat format) => new(
        $"Config file format '{format}' is not supported. JSON is the only implemented format; additional formats may be introduced by optional extensions in a future release.");

    private SemaphoreSlim AcquireLock(string path) =>
        this.writeLocksByPath.GetOrAdd(Path.GetFullPath(path), static _ => new SemaphoreSlim(1, 1));
}
