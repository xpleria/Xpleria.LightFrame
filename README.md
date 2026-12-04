# Light Frame

Light Frame is a lightweight, async-first host–module–component architecture for .NET. It gives applications a shared structural model built around applications, modules, and components while leaving the actual design choices to the developer.

## Overview

Light Frame does not impose a single application structure. Instead, each team decides how the architecture should be organized:

- whether the application contains one module or many
- which components belong to each module
- which features are required and which are optional
- where extension points should exist

For very small applications, it is still perfectly valid to use just an application, or an application with a single module and no components at all. The framework is intentionally flexible, and the minimum requirement remains one application.

If a module defines a component as required, that component becomes part of the module's essential functionality and the system cannot operate without it.

## Plugins and extensibility

Plugins are optional extensions, not a fundamental architectural layer. A module may expose plugin infrastructure when needed, allowing teams or third parties to extend functionality without forcing every application or module to adopt a plugin-based design.

## Async-first design

Light Frame is designed around asynchronous lifecycle and extension hooks. This makes it a natural fit for modern .NET applications that need to handle:

- initialization
- shutdown
- I/O operations
- communication
- other asynchronous work without forcing synchronous abstractions

## Dependency scopes and configuration

The framework includes isolated dependency scopes so modules and components can maintain controlled boundaries. It also provides a dual JSON-backed configuration system with hot reload support for scenarios where configuration changes need to be detected and applied while the application is running.

## Real-time communication

For applications that require live monitoring or interaction, Light Frame offers optional SignalR integration. This allows running systems to expose:

- real-time logs
- notifications
- settings
- status information
- other application-specific data

Combined with the matching TypeScript client package, this can support dashboards, monitoring interfaces, remote control panels, and other browser-based tools.

## NuGet packages

Light Frame is split into core libraries and opt-in extensions. Install only the capabilities your application needs; NuGet restores declared package dependencies automatically.

| Package | Provides |
|---|---|
| `Xpleria.LightFrame.Abstractions` | Core contracts and interfaces. |
| `Xpleria.LightFrame` | Core application, module, component, configuration, and logging runtime. |
| `Xpleria.LightFrame.Configuration` | Modular configuration support. |
| `Xpleria.LightFrame.NewtonsoftJson` | Compatibility package for the legacy Newtonsoft.Json configuration model (`JsonConfig`, `ComponentConfig<TDevConfig,TUserSettings>`, `dev-config.json`/`user-settings.json`). |
| `Xpleria.LightFrame.SelfHost` | Self-hosting integration. |
| `Xpleria.LightFrame.Web.Abstractions` | ASP.NET Core web contracts. |
| `Xpleria.LightFrame.Web` | ASP.NET Core and SignalR integration. |
| `Xpleria.LightFrame.Cloud` | Cloud-hosted runtime integration. |
| `Xpleria.LightFrame.Observability` | OpenTelemetry and health-check integration. |
| `Xpleria.LightFrame.NLog` | NLog logging integration. |
| `Xpleria.LightFrame.Logging.Serilog` | Serilog logging integration. |
| `Xpleria.LightFrame.Topshelf` | Legacy Topshelf compatibility integration; obsolete. |
| `Xpleria.LightFrame.SelfHost.Topshelf` | Legacy Topshelf self-host compatibility integration; obsolete. |

New to Light Frame? Start with [the getting-started guide](docs/consumers/getting-started.md).

Install a package with `dotnet add package <PackageId>`, replacing `<PackageId>` with one of the names above. The Topshelf integrations are retained for compatibility; prefer the current hosting packages for new applications.

The core packages do not depend on Newtonsoft.Json. New components declare their settings with `IComponentConfig` from `Xpleria.LightFrame.Configuration`. Applications that still use the legacy `JsonConfig` model add `Xpleria.LightFrame.NewtonsoftJson` and call `services.AddLightFrameNewtonsoftJson()`; without that registration, an element that declares a legacy config stops start-up with a message naming it. The SelfHost entry points register it automatically. A plain console host that loads a SelfHost module must call it itself.

## Supported frameworks

The libraries target `net10.0` (LTS) and `net8.0`. .NET 8 reached the end of Microsoft support on November 10, 2026 and no longer receives security updates; the `net8.0` target is kept for existing applications through the 0.x releases and will be reassessed before 1.0. Prefer `net10.0` for new applications.

## Hosting environments

Light Frame is designed to work across different hosting models, including:

- console applications
- Windows services
- ASP.NET Core applications
- cloud-hosted runtimes

The goal is not to make hosting models identical, but to provide a common structural vocabulary and set of capabilities that can be used consistently across them.

## Design philosophy

In short, Light Frame provides the building blocks rather than the architecture. It offers a coherent model for organizing:

- applications
- modules
- components
- required functionality
- optional extensions

This allows each project to decide how those pieces should be composed, from a very small app built with only an application, or an application plus a single module, to a larger modular system with multiple independently organized modules and optional third-party extensions.

## Status

Light Frame is currently a work in progress, and its APIs and capabilities continue to evolve.