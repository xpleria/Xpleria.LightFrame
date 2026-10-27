// -------------------------------------------------------------------------------
// <copyright file="OrderedCamelCasePropertyNamesContractResolver.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

/// <summary>
/// A contract resolver to resolve properties in camel case and alphabetical order.
/// </summary>
public class OrderedCamelCasePropertyNamesContractResolver : CamelCasePropertyNamesContractResolver
{
    /// <inheritdoc/>
    protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization)
    {
        var @base = base.CreateProperties(type, memberSerialization);
        return [.. @base
            .OrderBy(p => p.Order ?? int.MaxValue)
            .ThenBy(p => p.PropertyName, StringComparer.CurrentCulture)];
    }
}