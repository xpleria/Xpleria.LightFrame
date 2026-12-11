// -------------------------------------------------------------------------------
// <copyright file="ObservabilityEndpointTests.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using Xpleria.LightFrame.Observability;
using Xunit;

/// <summary>Tests OTLP signal endpoint rewriting.</summary>
public sealed class ObservabilityEndpointTests
{
    /// <summary>Base paths, signal paths, escaped segments, and queries are preserved correctly.</summary>
    [Theory]
    [InlineData("http://c:4318", "/v1/traces", "http://c:4318/v1/traces")]
    [InlineData("http://c:4318/", "/v1/metrics", "http://c:4318/v1/metrics")]
    [InlineData("http://c:4318/otel/", "/v1/logs", "http://c:4318/otel/v1/logs")]
    [InlineData("http://c:4318/otel", "/v1/traces", "http://c:4318/otel/v1/traces")]
    [InlineData("http://c:4318/v1/traces", "/v1/logs", "http://c:4318/v1/logs")]
    [InlineData("http://c:4318/otel/v1/metrics/", "/v1/traces", "http://c:4318/otel/v1/traces")]
    [InlineData("http://c:4318/otel?key=value", "/v1/logs", "http://c:4318/otel/v1/logs?key=value")]
    [InlineData("http://c:4318/my%20prefix/", "/v1/logs", "http://c:4318/my%20prefix/v1/logs")]
    public void GetSignalEndpoint_RewritesPath(string input, string signal, string expected)
    {
        Assert.Equal(expected, LightFrameObservabilityExtensions.GetSignalEndpoint(new Uri(input), signal).AbsoluteUri);
    }
}
