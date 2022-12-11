// -------------------------------------------------------------------------------
// <copyright file="JsonConfig.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Threading.Tasks;
    using Newtonsoft.Json;
    using Xpleria.App.Logging;

    /// <summary>
    /// The abstract class for application JSON config.
    /// </summary>
    public abstract class JsonConfig : IJsonConfig
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="JsonConfig"/> class.
        /// </summary>
        protected JsonConfig()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="JsonConfig"/> class.
        /// </summary>
        /// <param name="schemaFileName">The fully qualified name of the file that contains the schema.
        /// It is assumed that the file is embedded in the same assembly as the derived class of
        /// <see cref="JsonConfig"/>.</param>
        protected JsonConfig(string schemaFileName)
            : this(schemaFileName, null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="JsonConfig"/> class.
        /// </summary>
        /// <param name="schemaFileName">The fully qualified name of the file that contains the schema.
        /// It is assumed that the file is embedded in the given assembly.</param>
        /// <param name="assembly">The assembly in which the config file is embedded.</param>
        protected JsonConfig(string schemaFileName, Assembly? assembly)
        {
            assembly ??= this.GetType().Assembly;

            using var stream = assembly.GetManifestResourceStream(schemaFileName);
            if (stream == null)
            {
                throw new InvalidOperationException($"The JSON Schema file does not exist: {schemaFileName}");
            }

            using var reader = new StreamReader(stream);
            this.Schema = reader.ReadToEnd();
        }

        /// <inheritdoc/>
        public event EventHandler<ConfigUpdatedEventArgs>? ConfigUpdated;

        /// <inheritdoc/>
        [JsonIgnore]
        public virtual string Schema { get; set; } = string.Empty;

        /// <summary>
        /// Gets the application dev config from the dev config file.
        /// </summary>
        /// <typeparam name="TJsonConfig">The type of the JSON config object.</typeparam>
        /// <param name="filePath">The full path to the JSON config file.</param>
        /// <returns>The application dev config.</returns>
        public static TJsonConfig GetJsonConfig<TJsonConfig>(string filePath)
            where TJsonConfig : JsonConfig, new()
        {
            var jsonConfig = new TJsonConfig();
            var folder = Path.GetDirectoryName(filePath);
            if (folder is not null)
            {
                Directory.CreateDirectory(folder);
            }

            if (!File.Exists(filePath))
            {
                return new TJsonConfig();
            }

            var configString = string.Empty;

            using (var stream = File.OpenRead(filePath))
            using (var reader = new StreamReader(stream))
            {
                configString = reader.ReadToEnd();
            }

            var configContainer = new ConfigContainer();
            if (!string.IsNullOrEmpty(configString))
            {
                configContainer = JsonConvert.DeserializeObject<ConfigContainer>(configString);
            }

            var assemblyQualifiedName = jsonConfig.GetType().AssemblyQualifiedName;
            if (assemblyQualifiedName is null)
            {
                return jsonConfig;
            }

            var applicationConfig = new ComponentConfig<TJsonConfig, EmptyJsonConfig>();

            if (configContainer?.List.ContainsKey(assemblyQualifiedName) == true)
            {
                jsonConfig = configContainer.List[assemblyQualifiedName] as TJsonConfig;
            }
            else if (jsonConfig.GetType().FullName != typeof(EmptyJsonConfig).FullName)
            {
                var assemblyInfo = assemblyQualifiedName.Split(',');
                var keysFound = configContainer?.List.Keys.Where(aqn => aqn.Split(',')[0].Equals(assemblyInfo[0], StringComparison.InvariantCulture)).ToList();
                if (keysFound?.Any() == true && configContainer is not null)
                {
                    foreach (var key in keysFound)
                    {
                        // TODO: Delele old key?
                        jsonConfig = configContainer.List[key] as TJsonConfig;
                    }
                }
            }

            return jsonConfig ?? new TJsonConfig();
        }

        /// <inheritdoc/>
        public virtual void ResetToDefaults()
        {
        }

        /// <inheritdoc/>
        public virtual string Serialize() => JsonConvert.SerializeObject(this);

        /// <inheritdoc/>
        public virtual IJsonConfig UpdateConfig(string config)
        {
            JsonConvert.PopulateObject(config, this);

            if (this.ConfigUpdated != null)
            {
                foreach (EventHandler<ConfigUpdatedEventArgs> subscriber in this.ConfigUpdated.GetInvocationList())
                {
                    Task.Run(() =>
                    {
                        try
                        {
                            subscriber.Invoke(this, new ConfigUpdatedEventArgs(this));
                        }
                        catch (Exception e)
                        {
                            Console.WriteLine(e.Message);
                            throw;
                        }
                    });
                }
            }

            return this;
        }
    }
}
