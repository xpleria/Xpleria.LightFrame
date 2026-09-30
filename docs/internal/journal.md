# Project Journal

This journal captures the current state of the architecture, design strengths, weaknesses, and areas for future improvement. It is meant to evolve alongside the project.

---

## Architecture Overview

The system is built around a host–module–plugin model:

- **Application → Modules → Plugins**, all implementing a shared `IComponent` contract (`Name`, `Icon`, `Config`, `Init()`).
- Each module owns its own nested `IServiceProvider`, built from the plugins loaded into that module.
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
The framework currently pulls in a fairly large set of dependencies: Newtonsoft.Json, SignalR and Mono.Options.

### Fragile config identity
Config keys derived from `AssemblyQualifiedName` are vulnerable to type renames or assembly version changes.  
This needs a real migration/versioning strategy.

### Inconsistent error handling
Some exceptions are logged and swallowed, others logged and rethrown, with no clear policy.  
This makes it difficult to reason about application safety after failures.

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

- How should config versioning and migration be implemented?
- What is the long-term plan for plugin compatibility and versioning?

---

## Next Steps

- Add async lifecycle hooks.
- Fix initialization and namespace bugs.
- Introduce a config versioning strategy.
- Draft the architecture overview document.

---

## Completed Tasks

- [x] Removed the necessity for Topshelf dependency for console & self-host applications. This does not implement windows service support, but it does allow the framework to run in console mode without requiring Topshelf.
- [x] Moved NLog dependencies to optional NuGet packages, allowing users to choose their preferred logging framework.
- [x] Removed AutoMapper dependency.
- [ ] Refactor `Constants` to eliminate global static state and improve testability — **not done yet**:
  `Constants` is still a `static class` backed by `ConstantsConfig` with first-call-wins
  `Initialize`. Tracked in the upgrade plan (Level 3, Phase 3: mark `[Obsolete]`, move layout to the
  `Configuration` package). Fix this claim in the journal, not the plan.
- [x] Added async lifecycle hooks (`InitAsync`, `EnableAsync`, `DisableAsync`, `RunAsync`, etc.).
- [x] Fixed two bugs in `DependencyInjection/DefaultConfiguration.cs` found while reviewing the upgrade
  plan: the `Dependencies` folder exclusion compared a **full path** to a folder name (so it never
  excluded anything) — now compares the leaf name; and an early `return` in the `Modules` branch
  skipped the per-module `ScanRegistrations<IModule>` pass entirely.
- [ ] **Neither scanner fix has a regression test.** The only test file is `ConstantsTests.cs` (3 tests,
  all about `Constants` initialization); `dotnet test` passes 3/3 today. Both tests are writable now —
  `Constants.ResetForTests()` + `Constants.Initialize(ConstantsConfig)` point `ModulesFolderPath` at a
  temp tree, so no de-static prerequisite. Scheduled as **Phase 0 item 0** (first commit), spec in
  Level 8.C, cross-referenced from Level 2.3 step 1 and the Level 2.4 checklist.
- [ ] `ScanRegistrations` still swallows failures: a bare `catch { /* ignore bad assemblies */ }` per
  DLL, plus a single `GetTypes()` call that drops *every* valid type on `ReflectionTypeLoadException`.
  Logging is required in the Level 2 rewrite (2.2.A / 2.3 step 3); the base-directory scan also still
  reflects over every `*.dll` in `AppContext.BaseDirectory` (2.1.1 #3–#4).
- [ ] Test-infra defects found while checking the above (recorded in Phase 0 item 5): the import chain
  is `test/Directory.build.props` → `build/common.test.props`; the filename's lowercase `b` only works
  because Windows is case-insensitive, so it is fragile on the Linux CI
  (`bitbucket-pipelines.yml` is on a `dotnet/core/sdk:3.1` image — too stale to build `net8.0;net10.0`,
  and it invokes `jb inspectcode` on a `.sln` while the repo has `.slnx`). `IsTestProject` is only set
  for project names ending `.UnitTest`, but this project is `Xpleria.LightFrame.Tests`.
- [ ] Upgrade plan (`docs/upgrade/`, Levels 0–10) — revised through eight review rounds; not yet
  implemented. Start at Phase 0.5 (design decisions), which gates Phase 1.