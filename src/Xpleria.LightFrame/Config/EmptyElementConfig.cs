// -------------------------------------------------------------------------------
// <copyright file="EmptyElementConfig.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System;

/// <summary>
/// The element configuration of an element that declares no legacy dev config and no legacy user
/// settings — the default of every <see cref="BaseElement"/>. It needs no legacy store and no
/// <see cref="IConfigStoreSerializer"/>.
/// </summary>
public sealed class EmptyElementConfig : IElementConfig
{
    /// <summary>
    /// The full type name of the legacy empty config type in <c>Xpleria.LightFrame.NewtonsoftJson</c>.
    /// Matched by name, exactly as before the move: a type derived from it is NOT empty.
    /// </summary>
    private const string LegacyEmptyJsonConfigFullName = "Xpleria.LightFrame.Config.EmptyJsonConfig";

    /// <inheritdoc/>
    public IJsonConfig DevConfig { get; set; } = new NoConfig();

    /// <inheritdoc/>
    public IJsonConfig UserSettings { get; set; } = new NoConfig();

    /// <summary>
    /// Gets a value indicating whether the given config declares nothing: either this type's
    /// placeholder or the legacy <c>EmptyJsonConfig</c> itself (not a type derived from it).
    /// </summary>
    /// <param name="config">The config to inspect.</param>
    /// <returns><see langword="true"/> if the config is an empty placeholder.</returns>
    public static bool IsEmpty(IJsonConfig? config) => config is null or NoConfig
        || string.Equals(config.GetType().FullName, LegacyEmptyJsonConfigFullName, StringComparison.Ordinal);

    /// <summary>
    /// The placeholder for "no config declared". It has no schema and cannot be updated.
    /// </summary>
    private sealed class NoConfig : IJsonConfig
    {
        /// <inheritdoc/>
        public event EventHandler<ConfigUpdatedEventArgs> ConfigUpdated
        {
            add
            {
                // Never raised: an undeclared config cannot change.
            }

            remove
            {
                // Nothing was subscribed.
            }
        }

        /// <inheritdoc/>
        public string Schema => string.Empty;

        /// <inheritdoc/>
        public void ResetToDefaults()
        {
            // Nothing to reset.
        }

        /// <inheritdoc/>
        public string Serialize() => "{}";

        /// <inheritdoc/>
        public IJsonConfig UpdateConfig(string updatedJsonConfig) =>
            throw new NotSupportedException("This element declares no config, so there is nothing to update.");
    }
}
