# Getting started with Light Frame

This guide shows how to build an application on Light Frame. The working example is
`examples/GenericHost/Xpleria.Example.GenericHost`; every code block below is taken from it.

## Packages and install

Light Frame packages are not published to NuGet.org yet (the release has not been cut). Until
then, reference the projects from a checkout of this repository, as the example does:

```xml
<ItemGroup>
  <ProjectReference Include="..\..\..\src\Xpleria.LightFrame\Xpleria.LightFrame.csproj" />
  <ProjectReference Include="..\..\..\src\Xpleria.LightFrame.Configuration\Xpleria.LightFrame.Configuration.csproj" />
</ItemGroup>
```

Once published, the install is `dotnet add package <PackageId>`. The packages are listed in the
root `README.md`. Pick the core package and add the extensions your application needs.

Targets are `net10.0` and `net8.0`. Prefer `net10.0` for new applications. .NET 8 reached end of
Microsoft support on 2026-11-10 and gets no security updates. The `net8.0` target is kept through
the 0.x releases and will be reassessed before 1.0.

## A minimal application

`Program.cs` from the example:

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xpleria.Example.GenericHost;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Logging.Serilog;

// --run-for=<seconds> is an example-only switch that stops the host after N seconds.
int? runForSeconds = args.Select(ParseRunFor).FirstOrDefault(seconds => seconds.HasValue);

// Serilog reads its sinks and levels from the "Serilog" section of appsettings.json.
var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

await ServiceFactory.RunConsoleApplicationAsync(configureServices: services =>
{
    // Serilog replaces the default console provider, on the host's single service collection.
    services.AddLogging(logging => logging.ClearProviders().AddLightFrameSerilog(configuration));

    // Consumer registrations go on the host's single service collection. This runs before the
    // host is built, so a hosted service added here starts before the application initializes.
    if (runForSeconds is int seconds)
    {
        services.AddHostedService(provider => new StopAfterHostedService(
            provider.GetRequiredService<IHostApplicationLifetime>(), seconds));
    }
});
```

`RunConsoleApplicationAsync` builds one Generic Host for the application. It scans the executable's
folder for modules, components and component configs, and returns when the host stops. You do not
write a module or application class to start a console application.

## Modules, components and plugins

A **module** groups related work. It is a class that derives from `ConsoleModule<TComponent, TPlugin>`
and is discovered by the scan. Its init runs after the host has started. The host reports started only
once the application is initialized, so a failure stops start-up.

A **component** is the unit of work a module owns. It derives from `ConsoleComponent`. The scan
registers components in the host container, so a component's constructor receives host services. The
example component takes `IOptions<GreetingSettings>` directly.

A **plugin** is an optional extension that a module can enable or disable at run time. Plugins derive
from `ConsolePlugin` and follow the same discovery rules. The example does not use one.

Module, component and plugin code from the example:

```csharp
public sealed class GreetingModule(IServiceProvider applicationServiceProvider, ILogger<GreetingModule> logger)
    : ConsoleModule<IComponent, IPlugin>("Greeting Module", applicationServiceProvider, logger)
{
    protected override Task OnInitAsync(CancellationToken cancellationToken)
    {
        this.Logger.LogInformation("Module initialized: {Module}", this.Name);
        return Task.CompletedTask;
    }

    // Called on host stop, after the components have been shut down.
    protected override Task OnShutdownAsync(CancellationToken cancellationToken)
    {
        this.Logger.LogInformation("Module shut down: {Module}", this.Name);
        return Task.CompletedTask;
    }
}
```

```csharp
public sealed class GreetingComponent(
    IServiceProvider applicationServiceProvider,
    ILogger<GreetingComponent> logger,
    IOptions<GreetingSettings> settings) : ConsoleComponent("Greeting Component", applicationServiceProvider, logger)
{
    protected override Task OnInitAsync(CancellationToken cancellationToken)
    {
        // The value comes from the settings file, after the host has bound it.
        var value = settings.Value;
        this.Logger.LogInformation("Settings read: Message='{Message}', Repeat={Repeat}", value.Message, value.Repeat);

        for (var line = 1; line <= value.Repeat; line++)
        {
            this.Logger.LogInformation("{Message} ({Line}/{Repeat})", value.Message, line, value.Repeat);
        }

        return Task.CompletedTask;
    }

    protected override Task OnShutdownAsync(CancellationToken cancellationToken)
    {
        this.Logger.LogInformation("Component shut down: {Component}", this.Name);
        return Task.CompletedTask;
    }
}
```

## Configuration with IComponentConfig

Settings use `IComponentConfig` from `Xpleria.LightFrame.Configuration` and `System.Text.Json`. The
derived class `ComponentConfig<TSettings>` is the convenient base. The example's settings class and
config:

```csharp
public sealed class GreetingSettings
{
    public string Message { get; set; } = "Hello from LightFrame";

    public int Repeat { get; set; } = 1;
}

public sealed class GreetingSettingsConfig : ComponentConfig<GreetingSettings>
{
    public override string RelativePath => "greeting/greeting-settings";

    public override string SectionName => "Greeting";

    // false is the default. Set it to true to watch the file and get IOptionsMonitor changes.
    public override bool ReloadOnChange => false;

    // false is the default. Only a component that opts in can be written by the settings hub.
    public override bool UserEditable => false;

    // Optional. The embedded schema is served to the settings UI (see the csproj).
    public override string? SchemaResourceName => "GreetingSettings.schema.json";
}
```

- **Location.** The file is `<config root>/<RelativePath>.json`. The config root comes from
  `--config-root=<folder>` if given, and otherwise from `Config/` under the working directory. The
  working directory is what the default config root is relative to, so run from the project folder
  or pass `--config-root`. The root and `--instance` are read from the command line, environment
  (`LightFrame_` prefix) and `appsettings.json`.
- **Creation and repair.** A missing file is created with the defaults. A section that is present but
  cannot be bound is quarantined to a `.bad` copy and replaced with defaults. Other sections in the
  same file are kept. A missing section is written with defaults, without quarantine.
- **Binding.** The section is bound to `IOptions<GreetingSettings>` before the host is built. Read
  `settings.Value` in your component.
- **Reload.** `ReloadOnChange = true` watches the file and exposes `IOptionsMonitor`. `false` gives a
  start-up snapshot through `IOptions`.
- **User editable.** `UserEditable` is `false` by default. The settings hub writes only components that
  set it to `true`.
- **Schema.** `SchemaResourceName` names an embedded resource in the config's own assembly. The
  example embeds `GreetingSettings.schema.json` with `LogicalName="GreetingSettings.schema.json"`. A
  missing resource is skipped; a schema that is present is read by the settings hub.

## Hosting options

| Model | Package | Entry point |
|---|---|---|
| Console or Generic Host | `Xpleria.LightFrame` | `ServiceFactory.RunConsoleApplicationAsync(...)` (shown above) |
| Self-hosted web application | `Xpleria.LightFrame.SelfHost` (with `Xpleria.LightFrame.Web`) | `ServiceFactory.RunSelfHostApplicationAsync(...)` in the `Xpleria.LightFrame.SelfHost` package |
| Cloud runtime | `Xpleria.LightFrame.Cloud` | `CloudService.RunAsync(...)` |
| Windows service or systemd | `Xpleria.LightFrame` | See the note below |
| Topshelf | `Xpleria.LightFrame.Topshelf`, `.SelfHost.Topshelf` | Obsolete. Do not use for new code. |

The hosting spine calls `AddWindowsService()` and `AddSystemd()` on every host. Each is a no-op
unless the process really runs under that service manager, so the same executable runs as a
console app, a Windows service (`sc.exe create ... binPath= <exe>`) or a systemd unit
(`Type=notify`). No other code is needed. Both are verified (2026-12-04) on a self-contained publish, from start through graceful
stop with exit code 0: as a systemd `Type=notify` unit, and as a Windows service under the SCM.
`tools/service-smoke/README.md` has the procedures and results.

## Logging

By default the console logger is used. To use a file logger, add one of these packages:

- `Xpleria.LightFrame.NLog`: `AddLightFrameNLog(ILoggingBuilder, bool debug = false)`.
- `Xpleria.LightFrame.Logging.Serilog`: `AddLightFrameSerilog(ILoggingBuilder, IConfiguration)`. It reads
  the `Serilog` section (the standard `Serilog.Settings.Configuration` shape). The one-argument
  overload `AddLightFrameSerilog(ILoggingBuilder)` configures no sink, so it writes nothing.

The GenericHost example wires Serilog in `Program.cs`. The configuration is built from its
`appsettings.json`, and the provider is registered on the host's service collection:

```csharp
var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

services.AddLogging(logging => logging.ClearProviders().AddLightFrameSerilog(configuration));
```

- The application references the sink packages that its `Serilog:Using` names. The example uses
  `Serilog.Sinks.Console`, and it copies `appsettings.json` to the output folder.
- Serilog's levels come from `Serilog:MinimumLevel`. The `Logging` section does not configure Serilog.

## Legacy Newtonsoft.Json model

The older `JsonConfig` and `ComponentConfig<TDevConfig,TUserSettings>` types live in
`Xpleria.LightFrame.NewtonsoftJson`. Applications that still use them add that package and call
`services.AddLightFrameNewtonsoftJson()`. Without that call, start-up stops with a message that names
the elements and the fix. The SelfHost entry points (`RunSelfHostApplicationAsync`) register the serializer
themselves. A SelfHost module loaded by a plain console host does not get it, so that host must call it. Use
`IComponentConfig` for new settings.

## Running the example

From the example folder:

```
dotnet run -c Release -- --run-for=5
```

`--run-for` stops the host after the given seconds. Ctrl+C takes the same shutdown path (the host's stop
runs the application's shutdown), but Ctrl+C was not exercised in the verification run.
