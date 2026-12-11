# Level 7 — Observability

## 7.1 Current state (verified)

**There is no observability stack today.** The codebase contains no OpenTelemetry package, no
health-check package, no metrics/tracing API. What exists:

- **Structured logging** via `Microsoft.Extensions.Logging` (Level 4) — the raw material
  (named placeholders, category, level, message) is already there. SignalR's `LogHub` lets the UI
  contribute log events.
- **No** `ActivitySource`/tracing, **no** `Meter`, **no** health-check endpoint, **no** metric
  counters, **no** trace-id correlation between logs and spans.

The previous guides claimed OpenTelemetry, Prometheus/Jaeger exporters, and `/health` endpoints
as if shipped — none exist. This chapter defines the (opt-in) target.

---

## 7.2 Target state (modernized, opt-in)

Provide a **`Xpleria.LightFrame.Observability`** extension package (`OpenTelemetry 1.19.1` +
`OpenTelemetry.Exporter.OpenTelemetryProtocol` 1.19.1 + `OpenTelemetry.Extensions.Hosting`
1.19.1 + `Microsoft.Extensions.Diagnostics.HealthChecks` 10.0.12). Everything here is opt-in —
core stays dependency-free.

### A. Health checks (fast, no external sinks)

```csharp
builder.Services
    .AddHealthChecks()
    .AddCheck<LightFrameHealthCheck>("application");   // ping the app/required components
    // .AddDbContextCheck<TContext>(...) / .AddUrlGroup(...) as needed

app.MapHealthChecks("/health");                        // or map to /health/live + /health/ready
```

In LightFrame, define a `LightFrameHealthCheck : IHealthCheck` that reports loaded
module/plugin state so `/health` reflects real framework health, not just process liveness.

**Mechanism correction (measured 2026-10-14):** `IApplicationContext` does **not** expose
`LoadedModules`, `LoadedComponents` or `LoadedPlugins` — they are `protected` on `BaseApplication`
and per-module typed lists on `BaseModule<,>`. Modules and plugins are read from
`IApplicationContext.ServiceProvider` (`GetServices<IModule>()` / `GetServices<IPlugin>()`, which is
how `BaseApplication.GetModule<T>` resolves them). Components have no generic enumeration surface,
so they are not reported; adding one is an Abstractions contract change and was deliberately not
made. The mapping is the consumer's, via `MapLightFrameHealth()` at the pipeline-moment seam —
core `Web` stays free of health-check types so that "core builds without any health-check
reference" remains true.

### B. OpenTelemetry (metrics, traces, logs) with OTLP export

```csharp
builder.Services.AddOpenTelemetry()
    .WithTracing(t => t
        .AddSource("Xpleria.LightFrame.*")      // framework activity sources
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddOtlpExporter())
    .WithMetrics(m => m
        .AddMeter("Xpleria.LightFrame.*")
        .AddAspNetCoreInstrumentation()
        .AddRuntimeInstrumentation()
        .AddOtlpExporter())
    .WithLogging(l => l.AddOtlpExporter());
```

- **Add `ActivitySource`/`Meter`** to the framework: one source per subsystem (hosting, config,
  web, logging) so consumers/sinks can opt in by name when trimming is on.
- **Log–trace correlation:** `ILogger` writes carry `TraceId`/`SpanId` once tracing is active
  (via `Activity`) **and** the tracking option is on — the structured JSON console formatter and OTLP
  log exporter then expose them (Level 4).

  **Mechanism correction (measured 2026-10-14):** this is *not* automatic.
  `LoggerFactoryOptions.ActivityTrackingOptions` defaults to `None`, so with an `Activity` active and
  `IncludeScopes=true` no `TraceId`/`SpanId` appears anywhere. Both halves are required:
  `ActivityTrackingOptions.TraceId | SpanId | ParentId` (these are `Microsoft.Extensions.Logging`
  *activity tracking* options, not OpenTelemetry flags) and `IncludeScopes=true` on the formatter —
  the single-line console does not emit scopes, so the default output is unchanged.
- **Configuration:** exporter endpoint, protocol (OTLP/gRPC/HTTP), and headers come from
  `appsettings` (OTLP standard env/`IConfiguration` keys), not hardcoded.

### C. Hubs as a monitoring surface

The existing SignalR `LogHub`/`NotificationHub` (Level 6) already give the UI a live log/notify
stream. Wire `SettingsHub` to `IOptionsMonitor` (Level 3) so the browser follows config changes —
this becomes the lightweight "live status" channel without adding a metrics sink to core.

---

## 7.3 Migration steps

1. Add the `Observability` extension package (OpenTelemetry + health checks) — core untouched.
2. Introduce `ActivitySource`/`Meter` constants in the framework, one per subsystem, raised by
   the package that owns the subsystem — core's `LightFrameDiagnostics` (hosting, logging),
   `LightFrameConfigurationDiagnostics` in the standalone configuration package (which therefore
   spells its name out, being unable to reference the shared constant) and `LightFrameWebDiagnostics`
   in the web package.

   **Correction:** no trimming/AOT annotation is warranted — there is no reflection in these types.
   The real hazard is that `AddSource`/`AddMeter` match by **name**, which the linker cannot see, so
   a trimmed consumer must keep the sources it wants alive (the observability extension holds static
   references to the core ones; the configuration and web packages keep theirs alive by raising
   them).
3. Add `LightFrameHealthCheck` backed by `IApplicationContext` state; map `/health`.
4. Enable OTLP export from configuration (the `Observability:Otlp` section binds
   `OtlpExporterOptions`: endpoint, protocol, headers, timeout; `Enabled=false` composes everything
   but the exporter); then verify `TraceId`/`SpanId` appear in structured logs — which needs step 2's
   tracking option *and* a scope-emitting formatter, not merely active tracing.
5. Keep everything behind the extension package so core stays sink-free.

---

## 7.4 Verification checklist

- [ ] Core + abstractions packages build **without** OpenTelemetry/health-check references.
- [ ] `/health` reports real loaded module/plugin state (Healthy/Degraded/Unhealthy). Components
  are not covered — see the §7.2.A mechanism correction.
- [ ] `.AddOpenTelemetry()` compiles with sources `Xpleria.LightFrame.*`.
- [ ] Structured JSON logs contain `TraceId`/`SpanId` when tracing is active **and**
  `ActivityTrackingOptions` is set — the option is not on by default (see the §7.2.B correction).
- [ ] OTLP exporter sends spans/metrics/logs to a configured endpoint (gRPC/HTTP).