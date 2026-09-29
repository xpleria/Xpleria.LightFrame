# Level 5 — Hosting & Service Lifecycle

## 5.1 Current state (verified)

LightFrame ships its **own** service-hosting layer instead of `Microsoft.Extensions.Hosting`.
It works, but it reimplements signal handling, single-instance, and lifecycle that the platform
already provides.

**Entry point — `ServiceFactory` (core, non-Topshelf), namespace `Xpleria.LightFrame`:**

```csharp
public static void     Run<TService>(IServiceInfo? = null, Action<IServiceCollection>? = null,
                       Action<IServiceProvider>? = null, HostingEnvironmentType = Production, bool singleInstanceProcess = true)
                       where TService : class, IService, new()
    => RunAsync<TService>(...).GetAwaiter().GetResult();

public static Task RunAsync<TService>(...) where TService : class, IService, new();
public static void     Run<TApplication, TApplicationDevConfig>(...);   // -> GenericService<TApplication>
public static Task     RunAsync<TApplication, TApplicationDevConfig>(...);
public static void     RunConsoleApplication(...);                      // -> ApplicationService
public static Task     RunConsoleApplicationAsync(...);
```

`RunAsync<TService>` body (facts):
1. `Constants.Initialize(ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs()));`
2. `AppDomain.CurrentDomain.AssemblyResolve += AssemblyResolver.ComponentResolver;`
3. `new ServiceStartupCoordinator().EnsureSingleInstance(singleInstanceProcess)` — if false,
   returns (after a `Console.ReadKey` wait).
4. `serviceInfo ??= ServiceInfo.Default();`
5. `var service = new TService();` (constructor-injected, `new()` — not DI-created).
6. `new ServiceSignalRegistrar().Register(service);`
7. local `ConfigureServices`: `AddSingleton<IOptionsProvider, BaseApplicationOptions>();` + caller's.
8. `await service.StartAsync(...)`; `await service.WaitForInitializationAsync()`;
   `await new ServiceLifecycleRunner().WaitForStopAsync(service)`.
9. `finally { signals.Unregister(); }`

**`ServiceStartupCoordinator` (single-instance)** — `internal class`; `EnsureSingleInstance` uses
**process-name counting**, not a mutex:

```csharp
var current = Process.GetCurrentProcess().ProcessName;
if (Process.GetProcessesByName(current).Length > 1) { /* log error + Console.ReadKey(); return false; */ }
```

**`ServiceSignalRegistrar`** — subscribes `Console.CancelKeyPress`, `AppDomain.CurrentDomain.
ProcessExit`, `AssemblyLoadContext.Default.Unloading`; `StopOnceAsync()` is idempotent (runs the
service's `StopAsync` at most once).

**`ServiceLifecycleRunner.WaitForStopAsync`** — waits on the `Stopped` event via a `TaskCompletionSource`.

**`GenericService<TApplication>` / `ApplicationService`** — hand-rolled: builds a `ServiceCollection`,
`BuildServiceProvider`, resolves `TApplication`, `InitAsync`, exposes `Started`/`Stopped` events.

**`IService` / `IService<TApplication>` / `IServiceInfo` / `IApplicationStartupConfig`** — the
service contracts (Level 1).

**Topshelf:** separate packages `Xpleria.LightFrame.Topshelf` + `Xpleria.LightFrame.SelfHost.Topshelf`
(`Topshelf 4.3.0`), with their own `ServiceFactory.Run` that also hooks `AssemblyResolve` and
adds an `OptionSet` `--topshelf-args`.

### Honest assessment

- ✅ Useful conveniences (`RunConsoleApplication`, `ServiceInfo.Default()`), and async-first lifecycles.
- ❌ **Reimplements the generic host.** `Host.CreateApplicationBuilder` + `AddWindowsService`/
  `AddSystemd` give you DI, configuration, logging, background services, health checks, graceful
  shutdown, and platform service integration for free.
- ❌ **Single-instance is not atomic.** Process-name counting has false positives (renamed/other
  processes) and race conditions; use a named `Mutex`/`Semaphore`.
- ❌ Constructor `new()` service creation bypasses DI.
- ❌ Topshelf is a deprecated fork of the generic host's Windows-service support — keep it only
  as an `[Obsolete]` compat package.

---

## 5.2 Target state (modernized on the generic host)

Replace the custom coordinator with `Microsoft.Extensions.Hosting 10.0.12` + platform service
integrations. A console app becomes:

```csharp
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService();              // or AddSystemd() for Linux
builder.Services.AddHostedService<ApplicationHostedService>();
builder.Services.AddHealthChecks();                 // Level 7
// ...LightFrame DI, config, logging (levels 1-4)...

var host = builder.Build();
await host.RunAsync();
```

**Single-instance with a mutex (correct):**

```csharp
using var mutex = new Mutex(initiallyOwned: true, @"Global\Xpleria.LightFrame.MyApp");
if (!mutex.WaitOne(TimeSpan.Zero)) { Console.Error.WriteLine("Another instance is already running."); return; }
await host.RunAsync();
```

**Background work** via `BackgroundService` replaces the custom service wait:

```csharp
public sealed class ApplicationHostedService : BackgroundService
{
    private readonly IApplication _application;
    public ApplicationHostedService(IApplication application) => _application = application;
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    { await _application.InitAsync(stoppingToken); await Task.Delay(Timeout.Infinite, stoppingToken); }
    public override async Task StopAsync(CancellationToken ct) { await _application.ShutdownAsync(ct); await base.StopAsync(ct); }
}
```

**SelfHost/Cloud (levels 6)** follow the same pattern: `Host.CreateApplicationBuilder()` +
`ConfigureWebHostDefaults` (for `SelfHost`/`Cloud` they already use `Host.CreateDefaultBuilder`/
`HostBuilder` — align them all onto one generic-host path).

**Topshelf** packages stay but become `[Obsolete]`: `IService`/`ServiceFactory.Run` get
obsolete-wrapped shims that internally call the generic host, or we delete them at the next major
and point consumers to `AddWindowsService()`.

---

## 5.3 Migration steps

1. Add `Microsoft.Extensions.Hosting` (+ `Microsoft.Extensions.Hosting.WindowsServices` /
   `.Systemd`) and `Microsoft.Extensions.Diagnostics.HealthChecks` (Level 7).
2. Rewrite `ServiceFactory.Run/RunAsync` bodies to build a generic host; the public signatures
   stay as shims so existing `Program.cs` calls keep working during migration.
3. Replace `ServiceStartupCoordinator.EnsureSingleInstance` with a named mutex.
4. Fold `ServiceSignalRegistrar`/`ServiceLifecycleRunner` into the host's built-in shutdown
   (host handles Ctrl+C/SIGTERM/service stop).
5. Make `GenericService<...>` a thin adapter over `IHostedService` (or replace with
   `BackgroundService`), resolving `TApplication` from DI, not `new()`.
6. Mark Topshelf packages `[Obsolete]`.

---

## 5.4 Verification checklist

- [ ] Console + Windows-service + systemd kinds all run off one generic-host path.
- [ ] Ctrl+C / OS-signal / service-stop triggers graceful `ShutdownAsync` and host stop.
- [ ] A second process instance is rejected atomically by the named mutex.
- [ ] `AddWindowsService` / `AddSystemd` packages build for net8.0;net10.0.
- [ ] Topshelf packages `[Obsolete]` warn with a migration pointer.
- [ ] `_ = await host.RunAsync()` and graceful `StopAsync` verified with health checks (Level 7).