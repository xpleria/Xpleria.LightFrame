// -------------------------------------------------------------------------------
// <copyright file="LightFrameObservabilityExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Observability;

using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Xpleria.LightFrame.Diagnostics;

/// <summary>
/// The opt-in observability surface: health checks over the framework's real state, and
/// OpenTelemetry metrics/traces/logs exported over OTLP. Nothing here is referenced by core or
/// Abstractions.
/// </summary>
/// <remarks>
/// <para>
/// Everything is driven from configuration under <c>Observability</c>. The rest of the
/// <c>Observability:Otlp</c> section binds onto <see cref="OtlpExporterOptions"/>:
/// <c>Endpoint</c>, <c>Protocol</c> (<c>Grpc</c> or <c>HttpProtobuf</c>; defaults to <c>Grpc</c>), <c>Headers</c>
/// (<c>name=value</c> pairs separated by <c>;</c>) and <c>TimeoutMilliseconds</c>. A key the
/// section does not set keeps the exporter's own default, which includes the standard
/// <c>OTEL_EXPORTER_OTLP_*</c> environment variables. No endpoint is hardcoded here.
/// </para>
/// <para>
/// <c>Observability:Otlp:Enabled</c> (default <see langword="true"/>) registers everything
/// <b>except</b> the OTLP exporter. The sources, meters and instrumentation stay: with no exporter
/// nothing is sent, and a consumer can still add its own processor or exporter afterwards. This is
/// the switch a test or a local run uses so no collector is contacted.
/// </para>
/// </remarks>
public static class LightFrameObservabilityExtensions
{
    /// <summary>
    /// The path the health endpoint is mapped to by default.
    /// </summary>
    public const string HealthPath = "/health";

    /// <summary>
    /// The configuration section this extension reads.
    /// </summary>
    public const string ConfigurationSectionName = "Observability";

    /// <summary>
    /// The name the framework health check is registered under in the health report.
    /// </summary>
    public const string HealthCheckName = "application";

    private static readonly JsonSerializerOptions ReportSerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Adds the framework health check and OpenTelemetry, for consumers composing an
    /// <see cref="IServiceCollection"/> directly.
    /// </summary>
    /// <param name="services">The service registry.</param>
    /// <param name="configuration">The application configuration read for the
    /// <c>Observability</c> section. May be <see langword="null"/>, in which case the exporter uses
    /// its own defaults and environment variables.</param>
    /// <returns>The service registry, for chaining.</returns>
    public static IServiceCollection AddLightFrameObservability(this IServiceCollection services, IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHealthChecks().AddCheck<LightFrameHealthCheck>(HealthCheckName);
        AddTelemetry(services, configuration);
        return services;
    }

    /// <summary>
    /// Adds the framework health check and OpenTelemetry, for consumers composing through an
    /// <see cref="IHostApplicationBuilder"/> (the <c>ConfigureHost</c> seam of the spine).
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="configuration">The configuration read for the <c>Observability</c> section;
    /// defaults to the builder's own configuration.</param>
    /// <returns>The builder, for chaining.</returns>
    public static IHostApplicationBuilder AddLightFrameObservability(this IHostApplicationBuilder builder, IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddHealthChecks().AddCheck<LightFrameHealthCheck>(HealthCheckName);
        AddTelemetry(builder.Services, configuration ?? builder.Configuration);
        return builder;
    }

    /// <summary>
    /// Maps the health endpoint, reporting each check's status and data as JSON.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder — the <see cref="WebApplication"/> handed
    /// to the pipeline-moment seam (the <c>configure</c> callback of
    /// <c>ConfigureAppInternal</c>/<c>RunAsync</c>), or any other.</param>
    /// <param name="pattern">The path to map. Defaults to <see cref="HealthPath"/>.</param>
    /// <returns>The endpoint convention builder, so the caller can tag the health endpoint the
    /// same way the framework tags module-owned endpoints.</returns>
    public static IEndpointConventionBuilder MapLightFrameHealth(this IEndpointRouteBuilder endpoints, string pattern = HealthPath)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        return endpoints.MapHealthChecks(pattern, new HealthCheckOptions { ResponseWriter = WriteReportAsync });
    }

    /// <summary>
    /// Maps the health endpoint with caller-supplied options, for consumers that want a different
    /// response writer, a predicate or an endpoint convention.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="pattern">The path to map.</param>
    /// <param name="options">The health-check endpoint options.</param>
    /// <returns>The endpoint convention builder, for chaining.</returns>
    public static IEndpointConventionBuilder MapLightFrameHealth(this IEndpointRouteBuilder endpoints, string pattern, HealthCheckOptions options)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(options);

        return endpoints.MapHealthChecks(pattern, options);
    }

    /// <summary>
    /// Registers OpenTelemetry with the framework's sources and meters, the ASP.NET Core, HTTP
    /// client and runtime instrumentation, and (unless switched off) the OTLP exporter.
    /// </summary>
    private static void AddTelemetry(IServiceCollection services, IConfiguration? configuration)
    {
        // Static references, deliberately: a registration matches sources and meters by NAME, which
        // the trimmer cannot see, so touching the members here is what keeps them in a trimmed
        // build. The web and configuration subsystems keep their own sources alive by raising them.
        _ = LightFrameDiagnostics.Hosting;
        _ = LightFrameDiagnostics.Logging;
        _ = LightFrameDiagnostics.HostingMeter;

        var otlpSection = configuration?.GetSection(ConfigurationSectionName + ":Otlp");
        var exporterEnabled = otlpSection?.GetValue("Enabled", defaultValue: true) ?? true;
        var otlp = exporterEnabled ? otlpSection : null;

        if (exporterEnabled && otlp is not null)
        {
            // Measured: the Action<OtlpExporterOptions> given to AddOtlpExporter is applied only when
            // the exporter itself is built — resolving IOptions<OtlpExporterOptions> shows the
            // defaults and no IConfigureOptions<OtlpExporterOptions> descriptor exists at all. The
            // section is therefore bound onto the default-name options as well, which is both the
            // surface a consumer can inspect and the one a test can pin; the per-signal configure
            // action below is kept because it is the exporter's own documented path. Both apply the
            // same values, so the belt and braces are idempotent, not a conflict.
            services.Configure<OtlpExporterOptions>(options => otlp.Bind(options));
        }

        var telemetry = services.AddOpenTelemetry();

        telemetry.WithTracing(tracing =>
        {
            tracing
                .AddSource(LightFrameDiagnostics.SourcePrefix + "*")
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation();

            if (exporterEnabled)
            {
                tracing.AddOtlpExporter(options => otlp?.Bind(options));
            }
        });

        telemetry.WithMetrics(metrics =>
        {
            metrics
                .AddMeter(LightFrameDiagnostics.SourcePrefix + "*")
                .AddAspNetCoreInstrumentation()
                .AddRuntimeInstrumentation();

            if (exporterEnabled)
            {
                metrics.AddOtlpExporter(options => otlp?.Bind(options));
            }
        });

        if (exporterEnabled)
        {
            telemetry.WithLogging(logging => logging
                .AddOtlpExporter(options => otlp?.Bind(options)));
        }
    }

    /// <summary>
    /// Writes the health report as JSON — the overall status plus every check's status,
    /// description and data — so the endpoint reports loaded state rather than a bare word.
    /// </summary>
    private static Task WriteReportAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var payload = new
        {
            status = report.Status.ToString(),
            totalDurationMs = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.Select(entry => new
            {
                name = entry.Key,
                status = entry.Value.Status.ToString(),
                description = entry.Value.Description,
                data = entry.Value.Data,
            }),
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(payload, ReportSerializerOptions), context.RequestAborted);
    }
}
