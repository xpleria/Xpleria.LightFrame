// -------------------------------------------------------------------------------
// <copyright file="UtcDateTimeConverterTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Text;
using System.Text.Json;
using Xunit;
using Xpleria.LightFrame.Converters;

/// <summary>
/// Tests that UTC timestamps keep their UTC kind when read from JSON.
/// </summary>
public sealed class UtcDateTimeConverterTests
{
    /// <summary>
    /// Preserves the UTC kind for an ISO 8601 UTC timestamp.
    /// </summary>
    [Fact]
    public void Read_ZuluTimestamp_PreservesUtcKind()
    {
        var input = JsonSerializer.Serialize("2026-10-26T19:00:00Z");
        var json = Encoding.UTF8.GetBytes(input);
        var reader = new Utf8JsonReader(json);
        Assert.True(reader.Read());

        var actual = new UtcDateTimeConverter().Read(ref reader, typeof(DateTime), new JsonSerializerOptions());

        Assert.Equal(DateTimeKind.Utc, actual.Kind);
        Assert.Equal(new DateTime(2026, 10, 26, 19, 0, 0, DateTimeKind.Utc), actual);
    }
}
