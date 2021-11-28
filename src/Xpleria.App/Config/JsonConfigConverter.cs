// -------------------------------------------------------------------------------
// <copyright file="JsonConfigConverter.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    using System;
    using System.Reflection;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;

    /// <summary>
    /// The JSON converter for ConfigContainer.
    /// </summary>
    public class JsonConfigConverter : JsonConverter
    {
        /// <inheritdoc/>
        public override bool CanConvert(Type objectType)
        {
            return typeof(IConfigContainer).GetTypeInfo().IsAssignableFrom(objectType.GetTypeInfo());
        }

        /// <inheritdoc/>
        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            if (reader is null)
            {
                throw new ArgumentNullException(nameof(reader));
            }

            if (reader.TokenType != JsonToken.StartObject)
            {
                return null;
            }

            var start = reader.Path.IndexOf("list['", StringComparison.InvariantCulture) + "list['".Length + 1;
            var end = reader.Path.LastIndexOf("']", StringComparison.InvariantCulture);
            var type = reader.Path[start..end];
            var jsonConfigType = Type.GetType(type);

            if (jsonConfigType != null)
            {
                var jObject = JObject.Load(reader);

                try
                {
                    var jToken = JToken.Parse(jObject.ToString());
                    var jsonConfig = jToken?.ToObject(jsonConfigType);
                    if (jsonConfig == null)
                    {
                        return null;
                    }

                    return (IJsonConfig)jsonConfig;
                }
                catch (JsonSerializationException)
                {
                    return Activator.CreateInstance(jsonConfigType);
                }
            }
            else
            {
                return new EmptyJsonConfig();
            }
        }

        /// <inheritdoc/>
        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
        {
            if (serializer is null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            serializer.Serialize(writer, value);
        }
    }
}
