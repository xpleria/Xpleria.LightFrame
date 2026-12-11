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
// 1. The lock must be PER-INSTANCE (-i/--instance) and in a WRITABLE, MACHINE-SCOPED location.
//    AppContext.BaseDirectory is wrong on both counts: it blocks distinct instances and can be
//    read-only for a Windows service. Path.GetTempPath() is per-user on Windows, so it is NOT
//    machine-scoped either — two instances under different accounts would not see each other.
var appName  = typeof(TApplication).Assembly.GetName().Name ?? "Xpleria.LightFrame";
var instance = Constants.GetInstance(Environment.GetCommandLineArgs());   // or IConfiguration["instance"]

static string MachineScopedDir()
{
    if (OperatingSystem.IsWindows())
    {
        // C:\ProgramData — shared across users (a Windows service runs as LocalSystem).
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Xpleria.LightFrame");
    }
    // /var/run for a system service; fall back to the temp dir for a per-user run.
    var run = "/var/run/xpleria-lightframe";
    try { Directory.CreateDirectory(run); return run; }
    catch (UnauthorizedAccessException) { return Path.Combine(Path.GetTempPath(), "xpleria-lightframe"); }
}

var lockDir = MachineScopedDir();
Directory.CreateDirectory(lockDir);
var lockPath = Path.Combine(lockDir, $"{appName}.{instance}.lock");

// 2. FileShare.None is the atomic guard and is portable (file locks work on Windows and Unix).
FileStream lockFile;
try
{
    // NO FileOptions.DeleteOnClose: with it, one instance's exit can unlink the file while another
    // still holds a lock on the now-deleted inode, after which a third instance creates a *fresh*
    // file and locks that — two instances running at once on Unix. Leaving a stale, empty lock file
    // behind is harmless: liveness comes from holding the lock, not from the file's existence.
    lockFile = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None,
                              bufferSize: 1);
}
catch (IOException ex) when (IsSharingViolation(ex))
{
    // 3. ONLY a sharing violation means "another instance". Permissions, a bad path, or a read-only
    //    filesystem must NOT be reported as contention.
    Console.Error.WriteLine($"Another '{instance}' instance is already running.");
    return;
}
catch (IOException ex)
{
    Console.Error.WriteLine($"Could not acquire the instance lock at '{lockPath}': {ex.Message}");
    return;   // or proceed without single-instance enforcement, per your policy
}

// Windows: a sharing violation is ERROR_SHARING_VIOLATION (32 => HRESULT 0x80070020).
// Unix: .NET enforces FileShare via advisory locks and reports a held lock with the same
// "being used by another process" wording, so this one check covers both. Do NOT match a bare
// substring like "locked" — that also matches unrelated I/O messages ("read-only locked volume",
// custom provider text) and would misreport a real failure as contention. Anything unmatched falls
// through to the second catch, which reports it as the error it is. Test both branches (Level 8).
static bool IsSharingViolation(IOException ex) =>
    ex.HResult == unchecked((int)0x80070020)
    || ex.Message.Contains("being used by another process", StringComparison.OrdinalIgnoreCase);

using (lockFile) { await host.RunAsync(); }   // released on exit; the (empty) lock file is left behind
```

> **ACL caveat:** a machine-scoped lock only works if every instance can *write* that directory. For
> a Windows service under LocalSystem that is true; for a service under a low-privilege account,
> either grant write access to the directory or make the lock **per-user** instead (accepting that
> two different accounts can then run two instances). Pick deliberately — it is a policy choice, not
> a detail.

A named `Mutex` is also a valid alternative — and it is **not** Windows-only, so portability is *not*
why the file lock is preferred. (Only the named *`Semaphore`* constructors are Windows-only: they
throw `PlatformNotSupportedException` on Unix.) The real reasons are narrower and concrete:

- `Mutex` is **thread-affine** — it must be released by the thread that acquired it, which does not
  compose with `await`;
- the `Global\` prefix (needed to cross sessions on Windows) requires privileges;
- named handles are **session-scoped by default** in modern .NET (`CurrentUserOnly` and
  `CurrentSessionOnly` both default to `true`), so two instances running as *different users* or in
  *different sessions* — precisely the service case — would not see each other's name unless you
  override the options.

A file lock has none of those caveats and is one code path with an obvious lifetime. If you do use a
named mutex, the `createdNew` overload is mandatory:

```csharp
// Keep the handle alive for the process lifetime: a named object ceases to exist when the last
// handle closes, and that is exactly what makes createdNew a liveness test. Do not Release/acquire
// it from other threads — a Mutex is thread-affine.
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

### 5.2.1 Who owns the web server, and where the deadlock test applies

The deadlock note above is only true under one of two ownership models. **Decide which, because it
changes both the readiness semantics and the test.**

**(1) Host owns the server (`GenericWebHostService`) — recommended.** `builder.ConfigureWebHostDefaults`
/ `builder.WebHost`, `WebApplication` built by the host. Modules **declare** their mappings in the
**load** moment (1.2.1, moment 2 — after `Build()`, when the container can hand them the modules); the
declarations are applied to the built `WebApplication` in the **pipeline** moment (moment 3);
`StartAsync` is the readiness gate. Consequences:

- the server starts *after* `IApplication.InitAsync` returns (hosted services run in registration
  order, and `GenericWebHostService` is registered as one);
- therefore **nothing in `InitAsync` may wait for the server** — that is exactly the deadlock the note
  warns about, and the deadlock test applies here.

**(2) Module owns the server (today's path).** `SelfHostModule` starts its own web host *inside*
module init and signals via `webHostStartedTcs`. Then the server exists *before* `InitAsync` returns,
so a module that awaits the server does **not** deadlock — but the host's `StartAsync` no longer gates
web readiness (the module does), and readiness ordering becomes the module's responsibility.

#### What model (1) does to the rest of the `SelfHostModule` hooks

`ConfigureSelfHostSettings` **stays whole** — it is not narrowed. Under model (1) the settings it
declares are consumed across the reordered moments, so splitting the hook would buy nothing and cost
consumers two timings for one class:

| Setting / hook | When it is read | Where it goes under model (1) |
|----------------|-----------------|-------------------------------|
| `EnableFrameworkHubs` | `ConfigureApp`, i.e. the **pipeline** moment | Set in **load** (before the pipeline) — same as the web settings. |
| `Url` | `UseUrls`, and Kestrel binds at server start | Apply after `Build()` via `app.Urls.Add(...)` (or an equivalent deferred options write). **Precedence:** per the Kestrel docs, when `Listen*` is also used, the `Listen` endpoints **override** the `UseUrls`/`app.Urls` values — so a consumer's `ConfigureKestrel` calling `Listen` wins and their `Url` is ignored. That matches today's `UseUrls` + `UseKestrel` behaviour; state it rather than letting it surprise someone. |
| `ConfigureKestrel(KestrelServerOptions)` | when the server starts | Apply through a **deferred `IConfigureOptions<KestrelServerOptions>`** resolved from the container — and give its declaration source the **same "throws if read before load completes" guard** as the CORS options source (6.2.0). Resolving `KestrelServerOptions` early caches empty settings exactly the same way, and here the symptom is a server that binds to the wrong addresses. |
| `LaunchBrowser` / `BrowserTitle` | **start** | Read late — no change. |
| `ConfigureHost(IWebHostBuilder)` | **pre-`Build()`** — it mutates the builder | **Cannot move.** It needs the builder before `Build()`, when no module instance exists. This is a **real breaking change** — see below. |

Only the last row is a genuine break, and it must be called out rather than quietly dropped:

> **`ConfigureHost(IWebHostBuilder)` is broken by model (1).** It mutates the `IWebHostBuilder` before
> `Build()`, and under host-owned serving the module instance does not exist at that point. Replacement:
> move host-builder customization to a **pre-`Build()` hook that does not require a module instance** —
> the application/service entry level (which owns `Program.cs` / the builder) or an assembly-level
> declarative registration. List it in Level 10's "broken deliberately" section with that replacement,
> and fail loudly (compile error from removing the member) rather than leaving an override that never
> runs.

> **Do not mix them.** The plan's Level 6 target (a `WebApplication` passed to `ConfigureAppInternal`,
> the host's pipeline) implies model (1); the deadlock warning assumes model (1); but the current
> `SelfHostModule` implements model (2). Pick (1) for the modernized path, keep (2) only as the
> migration bridge, and say so explicitly — otherwise the deadlock test is written against the wrong
> model and passes for the wrong reason. Under model (2) the test becomes "the module's own
> `webHostStartedTcs` is completed before init proceeds," not "the host is ready."
>
> **Ownership is not the only thing this decision changes.** Switching to model (1) also moves which
> container serves controllers and hubs — from the module's own web-host container to the host's —
> which is the isolation trade-off decided in Level 2.2.D. Change ownership and container scope in
> separate, individually tested steps.

**SelfHost/Cloud (levels 6)** follow the same pattern: `Host.CreateApplicationBuilder()` +
`ConfigureWebHostDefaults` (for `SelfHost`/`Cloud` they already use `Host.CreateDefaultBuilder`/
`HostBuilder` — align them all onto one generic-host path and onto one ownership model).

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

- [x] Console + Windows-service + systemd kinds all run off one generic-host path. *(2026-12-04: `tools/service-smoke` ran under systemd and the Windows SCM. Start, graceful stop and exit 0 passed on both. Before `e7ed676` neither started: systemd timed out, and Windows failed with error 1053.)*
- [ ] Ctrl+C / OS-signal / service-stop triggers graceful `ShutdownAsync` and host stop. *(2026-12-04: service-stop is verified on both managers: `systemctl stop` sends SIGTERM, then `sc stop`. Both ran `OnShutdownAsync` to the end. An interactive Ctrl+C is not exercised yet.)*
- [ ] A second process instance is rejected atomically by the per-instance file lock; a *different*
      `-i/--instance` is allowed to start.
- [ ] The app's init gate uses `IHostedService.StartAsync`; the host does not report ready before
      `InitAsync` completes; a module that needs the server first is covered by a deadlock test.
- [ ] Web-server ownership decided (5.2.1): host-owned `GenericWebHostService` vs module-owned; the
      deadlock test asserts *that* model's readiness semantics (they are not interchangeable).
- [x] `AddWindowsService` / `AddSystemd` packages build for net8.0;net10.0. *(Both are called in `GenericService<T>.ConfigureHost` since `e7ed676`, and the solution builds for both TFMs.)*
- [ ] Topshelf packages `[Obsolete]` warn with a migration pointer.
- [ ] `_ = await host.RunAsync()` and graceful `StopAsync` verified with health checks (Level 7).