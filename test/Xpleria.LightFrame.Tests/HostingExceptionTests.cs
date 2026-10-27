// -------------------------------------------------------------------------------
// <copyright file="HostingExceptionTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Cloud.Hosting;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Hosting;
using Xpleria.LightFrame.SelfHost.Hosting;
using Xunit;

/// <summary>
/// Hosting failures retain their original exception and stack through InnerException, while the
/// boundary adds the values a consumer needs to diagnose which host/startup configuration failed.
/// </summary>
public sealed class HostingExceptionTests
{
    /// <summary>
    /// A cloud-host configuration failure identifies the environment, the startup type and which
    /// configuration callbacks were in play, and keeps the original exception.
    /// </summary>
    [Fact]
    public void CloudHost_WhenConfigurationFails_WrapsWithStartupContextAndOriginalException()
    {
        var original = new InvalidOperationException("cloud callback failed");

        var exception = Assert.Throws<LightFrameHostStartException>(() =>
            CloudHost.RunAsync(
                HostingEnvironmentType.Development,
                configureServices: _ => throw original,
                configure: _ => { },
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(original, exception.InnerException);
        Assert.Equal("Cloud", exception.HostKind);
        Assert.Equal("Build and start web application", exception.Operation);
        Assert.Equal(HostingEnvironmentType.Development.ToString(), exception.Context["HostingEnvironment"]);
        Assert.Equal("true", exception.Context["ConfigureServicesProvided"]);
        Assert.Equal("true", exception.Context["ConfigureApplicationProvided"]);
        Assert.Contains("HostingEnvironment=Development", exception.Message, StringComparison.Ordinal);
        Assert.Contains("cloud callback failed", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A self-host pipeline configuration failure includes the URL to which it was trying to bind
    /// and preserves the original exception instead of logging it twice and throwing it naked.
    /// </summary>
    [Fact]
    public void SelfHost_WhenPipelineConfigurationFails_WrapsWithUrlAndOriginalException()
    {
        var url = new Uri("http://127.0.0.1:0");
        var original = new InvalidOperationException("pipeline callback failed");

        var exception = Assert.Throws<LightFrameHostStartException>(() =>
            SelfHost.RunAsync(
                url,
                HostingEnvironmentType.Development,
                configureServices: _ => { },
                configureApp: _ => throw original,
                cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(original, exception.InnerException);
        Assert.Equal("SelfHost", exception.HostKind);
        Assert.Equal(url.ToString(), exception.Context["Url"]);
        Assert.Equal(HostingEnvironmentType.Development.ToString(), exception.Context["HostingEnvironment"]);
        Assert.Contains(url.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.Contains("pipeline callback failed", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The common exception copies its context at construction, so it is a stable diagnostic record
    /// rather than a view into a mutable caller dictionary.
    /// </summary>
    [Fact]
    public void LightFrameHostStartException_CopiesContextAndRetainsOriginal()
    {
        var original = new FormatException("bad settings");
        var context = new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConfigPath"] = "C:/app/settings.json" };

        var exception = new LightFrameHostStartException("SelfHost", "Load configuration", context, original);
        context["ConfigPath"] = "mutated";

        Assert.Same(original, exception.InnerException);
        Assert.Equal("C:/app/settings.json", exception.Context["ConfigPath"]);
        Assert.Contains("ConfigPath=C:/app/settings.json", exception.Message, StringComparison.Ordinal);
        Assert.Contains("bad settings", exception.Message, StringComparison.Ordinal);
    }
}
