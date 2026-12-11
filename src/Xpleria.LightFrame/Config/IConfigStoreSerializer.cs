// -------------------------------------------------------------------------------
// <copyright file="IConfigStoreSerializer.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System.Diagnostics.CodeAnalysis;

/// <summary>
/// Reads and writes the legacy application config stores (<c>dev-config.json</c> and
/// <c>user-settings.json</c>). The core package ships no implementation: the legacy model and its
/// serializer live in the <c>Xpleria.LightFrame.NewtonsoftJson</c> package, registered with
/// <c>services.AddLightFrameNewtonsoftJson()</c>. When no serializer is registered, the legacy
/// stores are not used at all, and an element that still declares a legacy dev config or user
/// settings fails application start-up instead of being silently ignored.
/// </summary>
public interface IConfigStoreSerializer
{
    /// <summary>
    /// Creates an empty store.
    /// </summary>
    /// <returns>A new store with no entries.</returns>
    IConfigStore CreateEmpty();

    /// <summary>
    /// Parses a store file's content.
    /// </summary>
    /// <param name="content">The non-empty file content.</param>
    /// <param name="store">The parsed store, when the content is valid.</param>
    /// <returns><see langword="true"/> if the content was parsed; <see langword="false"/> if it is
    /// not a valid store, in which case the caller backs the file up and starts from an empty store.</returns>
    bool TryDeserialize(string content, [NotNullWhen(true)] out IConfigStore? store);

    /// <summary>
    /// Serializes a store for writing back to its file.
    /// </summary>
    /// <param name="store">The store to serialize.</param>
    /// <returns>The file content.</returns>
    /// <exception cref="ConfigStoreSerializationException">The store cannot be serialized.</exception>
    string Serialize(IConfigStore store);
}
