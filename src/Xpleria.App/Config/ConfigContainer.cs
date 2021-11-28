// -------------------------------------------------------------------------------
// <copyright file="ConfigContainer.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    using System.Collections.Generic;
    using Newtonsoft.Json;

    /// <summary>
    /// The common container for config of the application, modules and plugins.
    /// </summary>
    public class ConfigContainer : IConfigContainer
    {
        /// <summary>
        /// Gets the list of config of application, modules and plugins.
        /// </summary>
        [JsonProperty(ItemConverterType = typeof(JsonConfigConverter))]
        public IDictionary<string, IJsonConfig> List { get; } = new Dictionary<string, IJsonConfig>();
    }
}
