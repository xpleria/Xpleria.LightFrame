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

In LightFrame, define a `LightFrameHealthCheck : IHealthCheck` that reports the union of loaded
module/plugin/component states (`LoadedModules`, `LoadedComponents`, `LoadedPlugins` from
`IApplicationContext`) so `/health` reflects real framework health, not just process liveness.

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
- **Log–trace correlation:** `ILogger` writes carry `TraceId`/`SpanId` automatically once tracing
  is active (via `Activity`); the structured JSON console formatter and OTLP log exporter expose
  them for free (Level 4).
- **Configuration:** exporter endpoint, protocol (OTLP/gRPC/HTTP), and headers come from
  `appsettings` (OTLP standard env/`IConfiguration` keys), not hardcoded.

### C. Hubs as a monitoring surface

The existing SignalR `LogHub`/`NotificationHub` (Level 6) already give the UI a live log/notify
stream. Wire `SettingsHub` to `IOptionsMonitor` (Level 3) so the browser follows config changes —
this becomes the lightweight "live status" channel without adding a metrics sink to core.

---

## 7.3 Migration steps

1. Add the `Observability` extension package (OpenTelemetry + health checks) — core untouched.
2. Introduce `ActivitySource`/`Meter` constants in the framework (guarded by trimming
   annotations for AOT).
3. Add `LightFrameHealthCheck` backed by `IApplicationContext` state; map `/health`.
4. Enable OTLP export from configuration; verify `TraceId`/`SpanId` appear in structured logs.
5. Keep everything behind the extension package so core stays sink-free.

---

## 7.4 Verification checklist

- [ ] Core + abstractions packages build **without** OpenTelemetry/health-check references.
- [ ] `/health` reports real loaded module/component/plugin state (Healthy/Degraded/Unhealthy).
- [ ] `.AddOpenTelemetry()` compiles with sources `Xpleria.LightFrame.*`.
- [ ] Structured JSON logs contain `TraceId`/`SpanId` when tracing is active.
- [ ] OTLP exporter sends spans/metrics/logs to a configured endpoint (gRPC/HTTP).