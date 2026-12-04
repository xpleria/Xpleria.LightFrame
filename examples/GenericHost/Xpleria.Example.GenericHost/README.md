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
