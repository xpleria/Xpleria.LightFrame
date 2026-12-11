// -------------------------------------------------------------------------------
// <copyright file="JsonSettings.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Newtonsoft.Json;

/// <summary> JSON Common settings. </summary>
public static class JsonSettings
{
    /// <summary> Gets the serializer settings. </summary>
    /// <value> The serializer settings. </value>
    public static JsonSerializerSettings SerializerSettings =>
        new()
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            ContractResolver = new OrderedCamelCasePropertyNamesContractResolver(),
            FloatFormatHandling = FloatFormatHandling.String,
            ReferenceLoopHandling = ReferenceLoopHandling.Serialize,
        };
}