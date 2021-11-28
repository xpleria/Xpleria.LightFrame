// -------------------------------------------------------------------------------
// <copyright file="ComponentConfig`2.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    /// <summary>
    /// The component config class.
    /// </summary>
    /// <typeparam name="TDevConfig">The type of the dev config object.</typeparam>
    /// <typeparam name="TUserSettings">The type of the user settings object.</typeparam>
    public class ComponentConfig<TDevConfig, TUserSettings> : IComponentConfig
        where TDevConfig : IJsonConfig, new()
        where TUserSettings : IJsonConfig, new()
    {
        /// <inheritdoc/>
        public IJsonConfig DevConfig { get; set; } = new TDevConfig();

        /// <inheritdoc/>
        public IJsonConfig UserSettings { get; set; } = new TUserSettings();
    }
}
