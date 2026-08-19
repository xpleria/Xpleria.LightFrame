# Project Journal

This journal captures the current state of the architecture, design strengths, weaknesses, and areas for future improvement. It is meant to evolve alongside the project.

---

## Architecture Overview

The system is built around a host–module–plugin model:

- **Application → Modules → Plugins**, all implementing a shared `IComponent` contract (`Name`, `Icon`, `Config`, `Init()`).
- Each module owns its own nested `IServiceProvider` and AutoMapper instance, built from the plugins loaded into that module.
- Configuration is split into **developer config** and **user settings**, both JSON-backed and hot‑reloadable via change events.
- Multiple hosting modes are supported: console, ASP.NET Core self-host, Windows service (Topshelf), and cloud hosting.
- SignalR hubs provide real-time logs, notifications, and settings updates to a UI.
- A parallel TypeScript package mirrors parts of the architecture (event emitter, hub client, stores).

Overall, the design resembles a lightweight OSGi-style modular host with consistent vocabulary across hosting environments.

---

## What’s Working Well

### Per-module DI isolation
Each module receives its own `IServiceProvider`, preventing cross-module registration collisions. This is a deliberate and valuable design choice that many plugin frameworks skip.

### Clear separation of dev config vs. user settings
Developer/admin-tuned settings and end-user settings are treated as distinct concepts, each with its own JSON store, schema list, and change events.

### Uniform hosting model
Console, web, self-host, and cloud modules all extend the same base module type. Switching hosting modes does not require learning a different plugin model.

### Built-in observability
Notifications, logs, and settings updates are pushed through SignalR hubs, providing a ready-made foundation for admin dashboards.

### Introspectable module/plugin state
`LoadedModules`, `FailedModules`, and `ConflictedModules` (and plugin equivalents) provide structured runtime state that can be surfaced in diagnostics or health endpoints.

---

## Issues and Pain Points

### Heavy dependency footprint
The framework currently pulls in a fairly large set of dependencies: Newtonsoft.Json, AutoMapper, NLog, SignalR, Mono.Options, and Topshelf. AutoMapper is also tied directly into the plugin contract through `ConfigureMapper`, which means every plugin ends up referencing it even if it doesn’t actually need mapping.

### Topshelf maintenance status
Topshelf is effectively unmaintained. `Microsoft.Extensions.Hosting.WindowsServices` would remove an external dependency and align with modern .NET hosting.

### Global static state
`Constants.Instance`, `Constants.BaseDirectory`, and `Constants.ConfigFolderPath` introduce global state that conflicts with the otherwise DI-first design.  
This makes testing and multi-instance hosting harder.

### Fragile config identity
Config keys derived from `AssemblyQualifiedName` are vulnerable to type renames or assembly version changes.  
A TODO comment acknowledges this but it needs a real migration/versioning strategy.

### Inconsistent error handling
Some exceptions are logged and swallowed, others logged and rethrown, with no clear policy.  
This makes it difficult to reason about application safety after failures.

### Synchronous lifecycle
`Init()`, `Enable()`, and `Disable()` are synchronous. Any module that needs I/O during startup will eventually require async lifecycle hooks.

---

## Potential Improvements

### Async lifecycle support
Introduce `InitAsync()`, `EnableAsync()`, and `DisableAsync()` to support modules that perform I/O or remote calls during startup.

### Health/status module
Use the existing module/plugin state tracking to expose a JSON or SignalR-based health endpoint.

### Hot-swap plugin loading
Leverage `AssemblyLoadContext` to load/unload plugins without restarting the application.

### Plugin manifests
Add manifest files declaring plugin dependencies, version ranges, and compatibility with the host framework.

### Minimal API support
Allow web plugins to register Minimal API endpoints instead of requiring MVC controllers.

### Config schema versioning
Implement versioned schemas and migrations to avoid orphaned user settings when types or assemblies change.

### Architecture documentation
Create a top-level architecture overview with diagrams explaining:
- Application → Module → Plugin hierarchy  
- Hosting modes  
- Config system  
- SignalR hubs  
- TypeScript package relationship  

This will make onboarding significantly easier.

---

## Open Questions

- Should AutoMapper be optional rather than part of the core plugin contract?
- Should Topshelf be removed in favor of built-in Windows service hosting?
- How should config versioning and migration be implemented?
- Should global static state be eliminated entirely?
- What is the long-term plan for plugin compatibility and versioning?

---

## Next Steps

- Add async lifecycle hooks.
- Replace Topshelf with built-in Windows service hosting.
- Fix initialization and namespace bugs.
- Introduce a config versioning strategy.
- Draft the architecture overview document.
