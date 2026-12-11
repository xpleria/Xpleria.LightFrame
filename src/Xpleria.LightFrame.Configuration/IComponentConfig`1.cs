// -------------------------------------------------------------------------------
// <copyright file="IComponentConfig`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

/// <summary>
/// The typed form of <see cref="IComponentConfig"/>, used by the reflection-free registration
/// path and by consumers that resolve settings as <c>IOptions&lt;TSettings&gt;</c>.
/// </summary>
/// <typeparam name="TSettings">The strongly typed settings POCO.</typeparam>
public interface IComponentConfig<out TSettings> : IComponentConfig
    where TSettings : class, new()
{
    /// <summary>
    /// Creates the default settings instance, written when the section is missing.
    /// </summary>
    /// <returns>A new default instance of <typeparamref name="TSettings"/>.</returns>
    new TSettings CreateDefaultInstance();
}
