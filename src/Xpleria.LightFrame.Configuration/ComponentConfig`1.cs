// -------------------------------------------------------------------------------
// <copyright file="ComponentConfig`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

/// <summary>
/// Convenience base for a component config: declares the settings type once and provides the
/// typed default instance. Subclasses declare <see cref="RelativePath"/> and
/// <see cref="SectionName"/>; everything else defaults to the safe value (JSON, no reload, not
/// user-editable) and can be overridden per component.
/// </summary>
/// <typeparam name="TSettings">The strongly typed settings POCO.</typeparam>
public abstract class ComponentConfig<TSettings> : IComponentConfig<TSettings>
    where TSettings : class, new()
{
    /// <inheritdoc/>
    public abstract string RelativePath { get; }

    /// <inheritdoc/>
    public abstract string SectionName { get; }

    /// <inheritdoc/>
    public Type SettingsType => typeof(TSettings);

    /// <inheritdoc/>
    public TSettings CreateDefaultInstance() => new();

    /// <inheritdoc/>
    object IComponentConfig.CreateDefaultInstance() => this.CreateDefaultInstance();

    /// <inheritdoc/>
    public virtual ConfigFileFormat Format => ConfigFileFormat.Json;

    /// <inheritdoc/>
    public virtual bool ReloadOnChange => false;

    /// <inheritdoc/>
    public virtual bool UserEditable => false;

    /// <inheritdoc/>
    public virtual string? SchemaResourceName => null;
}
