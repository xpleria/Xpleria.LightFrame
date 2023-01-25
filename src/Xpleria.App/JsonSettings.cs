// -------------------------------------------------------------------------------
// <copyright file="JsonSettings.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.App;

using Newtonsoft.Json;

/// <summary> JSON Common settings. </summary>
public class JsonSettings
{
    /// <summary> Gets the serializer settings. </summary>
    /// <value> The serializer settings. </value>
    public static JsonSerializerSettings SerializerSettings =>
        new ()
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            ContractResolver = new OrderedCamelCasePropertyNamesContractResolver(),
            FloatFormatHandling = FloatFormatHandling.String,
            ReferenceLoopHandling = ReferenceLoopHandling.Serialize,
        };
}
