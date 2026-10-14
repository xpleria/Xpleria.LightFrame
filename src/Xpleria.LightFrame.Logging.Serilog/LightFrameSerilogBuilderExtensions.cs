// -------------------------------------------------------------------------------
// <copyright file="LightFrameSerilogBuilderExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Logging.Serilog;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using global::Serilog;

/// <summary>
/// Extension methods for configuring LightFrame logging with Serilog, the counterpart of
/// <c>Xpleria.LightFrame.NLog</c>'s <c>AddLightFrameNLog</c>.
/// </summary>
public static class LightFrameSerilogBuilderExtensions
{
    /// <summary>
    /// Adds Serilog with log-context enrichment and no external configuration.
    /// </summary>
    /// <param name="builder">The logging builder.</param>
    /// <returns>The logging builder object.</returns>
    public static ILoggingBuilder AddLightFrameSerilog(this ILoggingBuilder builder)
    {
        return builder.AddSerilog(
            new LoggerConfiguration()
                .Enrich.FromLogContext()
                .CreateLogger(),
            dispose: true);
    }

    /// <summary>
    /// Adds Serilog, reading sinks, levels and enrichers from the given configuration's
    /// <c>Serilog</c> section (the standard <c>Serilog.Settings.Configuration</c> shape) and
    /// enriching from the log context so structured properties and the ambient
    /// <c>TraceId</c>/<c>SpanId</c> reach the sink.
    /// </summary>
    /// <param name="builder">The logging builder.</param>
    /// <param name="configuration">The application configuration whose <c>Serilog</c> section
    /// supplies the logger configuration.</param>
    /// <returns>The logging builder object.</returns>
    public static ILoggingBuilder AddLightFrameSerilog(this ILoggingBuilder builder, IConfiguration configuration)
    {
        return builder.AddSerilog(
            new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)
                .Enrich.FromLogContext()
                .CreateLogger(),
            dispose: true);
    }
}
