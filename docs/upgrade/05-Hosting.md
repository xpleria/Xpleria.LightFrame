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
  processes) and race conditions; use a per-instance file lock (see 5.2).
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

**Single-instance (corrected again).** The `Mutex` version was wrong (`WaitOne(0)` always re-succeeds
on the creating thread; `Mutex` is thread-affine across `await`; `Global\` needs privileges). The
`Semaphore` fallback was also wrong: **named `Semaphore` is Windows-only** — on Linux/macOS
`new Semaphore(1, 1, name)` throws `PlatformNotSupportedException`, so it is not portable. Use a
**file lock**, and get its two details right:

```csharp
// 1. The lock must be PER-INSTANCE (-i/--instance) and in a WRITABLE, machine-scoped location.
//    AppContext.BaseDirectory is wrong on both counts: it blocks distinct instances and can be
//    read-only for a Windows service.
var instance = Constants.GetInstance(Environment.GetCommandLineArgs());   // or IConfiguration["instance"]
var lockDir = Path.Combine(Path.GetTempPath(), "Xpleria.LightFrame");     // or %LOCALAPPDATA% / /var/run
Directory.CreateDirectory(lockDir);
var lockPath = Path.Combine(lockDir, $"{AppName}.{instance}.lock");

// 2. FileShare.None is the atomic guard and is portable (file locks work on Windows and Unix).
FileStream lockFile;
try
{
    lockFile = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
                              bufferSize: 1, FileOptions.DeleteOnClose);
}
catch (IOException)
{
    Console.Error.WriteLine($"Another '{instance}' instance is already running.");
    return;
}

using (lockFile) { await host.RunAsync(); }   // released (and, with DeleteOnClose, removed) on exit
```

If you specifically need a Windows-only named object, the `createdNew` overload is mandatory — but
prefer the file lock for one portable code path:

```csharp
using var mutex = new Mutex(initiallyOwned: true, name, out bool createdNew);
if (!createdNew) { Console.Error.WriteLine("Another instance is already running."); return; }
```

**Background work** via `IHostedService` — and **`StartAsync`, not `BackgroundService.ExecuteAsync`**,
so readiness is deterministic:

```csharp
public sealed class ApplicationHostedService(IApplication application) : IHostedService
{
    // The host awaits StartAsync before it reports "started". Returning from it means the
    // application is genuinely initialized — unlike BackgroundService.ExecuteAsync, which runs
    // fire-and-forget and would let the host report ready before InitAsync completes.
    public Task StartAsync(CancellationToken stoppingToken) => application.InitAsync(stoppingToken);

    public Task StopAsync(CancellationToken cancellationToken) => application.ShutdownAsync(cancellationToken);
}
```

> **Deadlock risk — test it explicitly.** Because `StartAsync` is awaited *before* the web server
> starts, any module whose `InitAsync` awaits something that only happens once the HTTP/host server
> is listening (a self-call to its own endpoint, a SignalR client callback, a health probe) will
> deadlock the whole host. This ordering is deliberate, so it must be covered by a test: start the
> host with a module that blocks on the server, and assert it either starts or fails fast with a
> clear error. If a module genuinely needs the server first, split its init into a `StartAsync` part
> (pre-server) and a `IHostedService`-ordered part (post-server) rather than blocking `StartAsync`.

> The earlier draft used `BackgroundService` and initialized inside `ExecuteAsync`, which does **not**
> block host startup — `StartAsync` would return immediately and the host would signal readiness
> before `InitAsync` ran. Implement `IHostedService.StartAsync` for deterministic readiness; use
> `BackgroundService` only for genuinely long-running work that is not a readiness gate.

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
3. Replace `ServiceStartupCoordinator.EnsureSingleInstance` with a **per-instance file lock** in a
   writable machine-scoped directory — not a `Mutex`/`Semaphore` held across `await` (see 5.2).
4. Fold `ServiceSignalRegistrar`/`ServiceLifecycleRunner` into the host's built-in shutdown
   (host handles Ctrl+C/SIGTERM/service stop).
5. Make `GenericService<...>` a thin adapter over `IHostedService` — implemented via
   `IHostedService.StartAsync`/`StopAsync` so readiness is deterministic — resolving `TApplication`
   from DI, not `new()`.
6. Mark Topshelf packages `[Obsolete]`.

---

## 5.4 Verification checklist

- [ ] Console + Windows-service + systemd kinds all run off one generic-host path.
- [ ] Ctrl+C / OS-signal / service-stop triggers graceful `ShutdownAsync` and host stop.
- [ ] A second process instance is rejected atomically by the per-instance file lock; a *different*
      `-i/--instance` is allowed to start.
- [ ] The app's init gate uses `IHostedService.StartAsync`; the host does not report ready before
      `InitAsync` completes; a module that needs the server first is covered by a deadlock test.
- [ ] `AddWindowsService` / `AddSystemd` packages build for net8.0;net10.0.
- [ ] Topshelf packages `[Obsolete]` warn with a migration pointer.
- [ ] `_ = await host.RunAsync()` and graceful `StopAsync` verified with health checks (Level 7).