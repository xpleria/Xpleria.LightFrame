// -------------------------------------------------------------------------------
// <copyright file="LightFrameConsoleLoggingExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Logging;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// Console-provider helpers for the structured-logging baseline.
/// </summary>
public static class LightFrameConsoleLoggingExtensions
{
    /// <summary>
    /// Adds the JSON console formatter with log scopes enabled, so structured log records carry
    /// their named properties and the ambient <c>TraceId</c>/<c>SpanId</c> once tracing is active.
    /// The single-line console remains the default (see
    /// <see cref="DependencyInjection.DefaultConfiguration.AddLogging(IServiceCollection)"/>); call
    /// this from the provider hook or host configuration to opt into structured output.
    /// </summary>
    /// <param name="builder">The logging builder.</param>
    /// <returns>The logging builder object.</returns>
    public static ILoggingBuilder AddLightFrameJsonConsole(this ILoggingBuilder builder)
    {
        builder.AddJsonConsole(options =>
        {
            options.IncludeScopes = true;
            options.TimestampFormat = "HH:mm:ss ";
            options.UseUtcTimestamp = true;
        });

        return builder;
    }
}
