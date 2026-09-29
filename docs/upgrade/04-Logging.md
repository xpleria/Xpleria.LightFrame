# Level 4 — Logging

## 4.1 Current state (verified)

LightFrame uses **`Microsoft.Extensions.Logging`** correctly — the abstractions are the only
logging API consumers see. Details:

**`DefaultConfiguration.AddLogging(IServiceCollection)`** (`DependencyInjection/DefaultConfiguration.cs`):

```csharp
services.AddLogging(logging =>
{
    logging.ClearProviders();
    logging.AddFilter("*", LogLevel.Trace);                      // <-- opens EVERYTHING by default
    if (LightFrameLogging.Configure is null)
        logging.AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "HH:mm:ss "; });
    else
        LightFrameLogging.Configure(logging);
});
```

- The injection point is the static hook `LightFrameLogging.Configure` (`Action<ILoggingBuilder>?`
  in `Logging/LightFrameLogging.cs`). Setting it once before building services overrides the
  default console logger.
- **`LogFactory`** (`Logging/LogFactory.cs`) — `Lazy<ILoggerFactory>`-backed with `Instance`,
  `GetLogger<TClass>()`, `GetLogger(string)`. There is **no** `Initialize` method and **no**
  nested `NullLogger` (the earlier docs invented both).

**NLog provider** — package **`Xpleria.LightFrame.NLog`** (references `NLog.Extensions.Logging`):

```csharp
// LightFrameLoggingBuilderExtensions
public static ILoggingBuilder AddLightFrameNLog(this ILoggingBuilder builder, bool debug = false)
    => builder.AddNLog(Path.Combine(AppContext.BaseDirectory,
        debug ? LoggingConstants.NLogDebugConfigFile : LoggingConstants.NLogConfigFile));

// LoggingConstants (internal): "NLog.config" / "NLog.debug.config"
// NLogConfig.CreateDefault(bool debug = false): emits embedded NLog.config if missing, loads it.
```

Wire it up: `LightFrameLogging.Configure = b => b.AddLightFrameNLog();` before building services.

**Real SignalR logging** — the Web `LogHub` lets browsers post log events; it `ILogger.Log*`
with a `"{message}"` template (Level 6).

### Honest assessment

- ✅ Uses the standard `ILogger` abstraction; provider pluggable via `LightFrameLogging.Configure`.
- ⚠️ `AddFilter("*", LogLevel.Trace)` enables **Trace for every category by default** — this is a
  troubleshooting setting, not a production default. Filter rules belong in configuration.
- ⚠️ The static `LightFrameLogging.Configure` hook is global mutable state; it must be set before
  service building and cannot be changed per scope. The generic-host model (Level 5) fixes this
  because `builder.Logging` is configured at the host level before providers resolve.
- ⚠️ No structured/enrichment helpers, no correlation (trace-id propagation links to Level 7).
- ⚠️ No logging analyzer coverage; log-template mistakes (e.g. ordinal `{0}`/`{1}` placeholders,
  non-constant templates) go unnoticed. (These are caught by `Microsoft.CodeAnalysis.NetAnalyzers`,
  already referenced — CA2254, CA2017, CA1727 — not by a separate logging package; see 4.2.)

---

## 4.2 Target state (modernized)

1. **Move logging configuration to the host.** With `Microsoft.Extensions.Hosting`
   (`builder.Logging`), configure providers declaratively — no static hook:

   ```csharp
   var builder = Host.CreateApplicationBuilder(args);
   builder.Logging.ClearProviders();
   builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));
   builder.Logging.AddSimpleConsole(o => { o.SingleLine = true; o.TimestampFormat = "HH:mm:ss "; });
   // optional providers via config-driven rules
   builder.Logging.AddFilter("Microsoft.Hosting", LogLevel.Warning);
   ```

   `Logging` section in `appsettings.json` drives levels/categories; remove the
   `AddFilter("*", LogLevel.Trace)` default.

2. **Keep `LogFactory` as a thin convenience** (many call sites use it), but source it from the DI
   container's `ILoggerFactory` instead of an independent `Lazy`. Add overloads to resolve from
   `IServiceProvider`.

3. **No separate logging-analyzers package exists.** `Microsoft.Extensions.Logging.Analyzers` is
   **not** a NuGet package (it never shipped). The same intent is covered by analyzers you already
   reference:

   - **`Microsoft.CodeAnalysis.NetAnalyzers`** (inbox, `10.0.400`) — `CA2254` (template must be a
     constant / not a variable message) and `CA2017` (parameter count mismatch in the template).
   - **`CA1727`** — prefer the named-placeholder `{Property}` form over ordinal `{0}`.
   - **`CA1848`** — prefer `LoggerMessage` (source-generated) delegates for hot paths.

   Just **make sure these rules are at `warning`/`error`** in `.editorconfig` (many CA rules ship as
   `none`/`silent`). The built-in `[LoggerMessage]` source generator lives in
   `Microsoft.Extensions.Logging.Abstractions` — no extra package required.

4. **Provider packages become thin builder extensions** on `ILoggingBuilder`, exactly like the
   existing `AddLightFrameNLog` — but keep the package name **`Xpleria.LightFrame.NLog`** (the
   earlier docs invented `Xpleria.LightFrame.Logging.NLog`; don't rename, don't duplicate).
   Add **`Xpleria.LightFrame.Logging.Serilog`** (`Serilog.Extensions.Hosting 10.0.0`) as the
   Serilog counterpart:

   ```csharp
   builder.Logging.AddSerilog(new LoggerConfiguration()
       .ReadFrom.Configuration(builder.Configuration)
       .Enrich.FromLogContext()
       .CreateLogger());
   ```

5. **Structured logging baseline:** use named placeholders `"{Property}"` in every template,
   set `UseConsole(opts => opts.FormatterName = ConsoleFormatterNames.Json)` for the JSON console
   formatter, and correlate with `Activity`/trace ids (Level 7) so `TraceId`/`SpanId` reach the
   structured log sink automatically with `AddOpenTelemetry`/enrichment.

---

## 4.3 Migration steps

1. Remove the `AddFilter("*", LogLevel.Trace)` default from `AddLogging`; drive filters from config.
2. Move provider wiring from `LightFrameLogging.Configure` into the host's `builder.Logging`.
3. Enable/raise CA2254, CA2017, CA1727 (and CA1848) in `.editorconfig` — **do not** add a
   `Microsoft.Extensions.Logging.Analyzers` package (it does not exist); fix all log-template
   findings.
4. Keep `AddLightFrameNLog`; add `Logging.Serilog` extension package with `AddLightFrameSerilog`.
5. Route `LogFactory` through DI `ILoggerFactory`; keep the static API as a deprecated shim.

---

## 4.4 Verification checklist

- [ ] Console logging works with `SingleLine` + timestamp; no `Trace`-everything default.
- [ ] `Logging` section in `appsettings.json` changes category levels at runtime (reloadOnChange).
- [ ] NLog and (new) Serilog extensions both build; structured output includes named properties.
- [ ] CA2254/CA2017/CA1727 enabled and passing with zero ordinal/non-constant-template warnings
      (Release); no non-existent analyzer package referenced.
- [ ] `LightFrameLogging.Configure` static hook removed or marked `[Obsolete]` in favor of host config.