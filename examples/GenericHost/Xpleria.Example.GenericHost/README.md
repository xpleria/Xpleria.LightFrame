# Xpleria.Example.GenericHost

A console application that runs LightFrame on the .NET Generic Host. It has one module
(`GreetingModule`) with one component (`GreetingComponent`), and its settings use the
`IComponentConfig` configuration system.

## Run

Run it from this folder. The default config root is relative to the working directory, so
running from another folder writes its `Config/` folder there.

```
dotnet run -c Release -- --run-for=5
```

- `--run-for=<seconds>` stops the host after that many seconds, so a run ends by itself.
  Without it, the application runs until Ctrl+C.
- `--config-root=<folder>` moves the config root, for example to keep test output out of the
  project folder.

The first run writes `greeting/greeting-settings.json` with the defaults. Edit that file and run
again to see the new values. The settings are read at start-up; `ReloadOnChange` is `false`.

## Logging

The example logs through Serilog (`Xpleria.LightFrame.Logging.Serilog`). `Program.cs` builds the
configuration from `appsettings.json` and registers `AddLightFrameSerilog(configuration)` on the
host's service collection. The `Serilog` section of `appsettings.json` sets the console sink, its
`outputTemplate` (which starts with `[SERILOG-EXAMPLE`, so the output can be told apart from other
loggers), and the minimum levels. The sink package is `Serilog.Sinks.Console`.

A run with `--run-for=3` prints lines like these and exits with code 0:

```
[SERILOG-EXAMPLE 02:15:52 INF] Xpleria.Example.GenericHost.Greeting.GreetingModule: Module initialized: Greeting Module
[SERILOG-EXAMPLE 02:15:52 INF] Xpleria.Example.GenericHost.Greeting.GreetingComponent: Settings read: Message='Hello from LightFrame', Repeat=1
[SERILOG-EXAMPLE 02:15:55 INF] Xpleria.Example.GenericHost.Greeting.GreetingModule: Module shut down: Greeting Module
```

To change the format or the levels, edit `appsettings.json` and run again. The file is copied to
the output folder at build time.
