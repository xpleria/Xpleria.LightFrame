# Level 3 — Configuration System

The most quoted-change area. The `.NET-Config-System.md` spec you pointed at describes the
**target** modular system: host-defined config root, per-component relative paths, strongly
typed settings + defaults, auto-create/repair/quarantine of files, `IOptions`/`IOptionsMonitor`
binding, JSON/YAML. It is **not** what the code does today. This chapter documents the real
current system first, then the target per that spec, and how to get from one to the other
without breaking existing consumers.

---

## 3.1 Current state (verified)

Config lives in `Xpleria.LightFrame.Config` and is **Newtonsoft.Json**-based, store-oriented,
and driven by static `Constants`. There is **no** `IConfigRoot`, **no** `IComponentConfig`, **no
YAML**, **no** `IOptions` binding, **no** `System.CommandLine`.

### 3.1.1 The store model

```csharp
// IConfigStore — the ONLY member
IDictionary<string, IJsonConfig> List { get; }

// IJsonConfig — a single config object
event EventHandler<ConfigUpdatedEventArgs> ConfigUpdated;
string Schema { get; }
void ResetToDefaults();
string Serialize();
IJsonConfig UpdateConfig(string updatedJsonConfig);

// IElementConfig — one element's pair
IJsonConfig DevConfig { get; set; }
IJsonConfig UserSettings { get; set; }
```

Concrete pieces:

- **`JsonConfig`** (abstract) — Newtonsoft-based. `Schema` is loaded from an embedded resource
  (JSON schema). `UpdateConfig(string)` calls `JsonConvert.PopulateObject` then **fires each
  `ConfigUpdated` subscriber on a fire-and-forget `Task.Run`**, printing + re-throwing on error.
  `ResetToDefaults()` is a no-op hook. Static `GetJsonConfig<TConfig>(filePath)` reads a file
  into a `ConfigStore` and matches config by assembly-qualified name (exact, then assembly-name
  prefix).
- **`ComponentConfig<TDevConfig, TUserSettings>`** — `DevConfig`/`UserSettings`, both `new()`
  `IJsonConfig` (typically `EmptyJsonConfig` for the unused half).
- **`ConfigStore`** — a `Dictionary<string, IJsonConfig>` serialized via
  `[JsonProperty(ItemConverterType = typeof(JsonConfigConverter))]`. Keys are the config type's
  assembly-qualified name (first-char lower-cased).
- **`EmptyJsonConfig`** — the "no settings" placeholder.
- **`JsonSettings`** — shared `JsonSerializerSettings` (camelCase, ignore-null, UTC, ordered).
- **`ConstantsConfig`** (POCO) + **static `Constants`** — folder/filename configuration, fed by a
  `constants` file (`-c/--constants`) or defaults; first-call-wins `Initialize`. **This is the
  "config root" today, except it is global static state rather than a host-owned root.**
- **`ConfigUpdatedEventArgs(JsonConfig)` / `ConfigStoreUpdatedEventArgs(IConfigStore)`** — event
  args (exact class names).

### 3.1.2 How files are created + reloaded today

`BaseApplication.InitDevConfigAsync` / `InitUserSettingsAsync`:
1. Build the config folder from `Constants.ConfigFolderName` / `ConfigFolderBasePath` /
   instance folder; files are `dev-config.json` and `user-settings.json`.
2. Create the folder if missing.
3. Read + deserialize into a `ConfigStore`.
4. For itself and each module/plugin, `ConfigureDevConfig(...)`/`ConfigureUserSettings(...)`
   wire a `ConfigUpdated` handler that fans out to `DevConfigStoreUpdated`/
   `UserSettingsStoreUpdated` then fire-and-forget rewrites the whole file.
5. `UpdateConfigFileAsync` serializes the store (indent + `JsonSettings`).

There is **no** quarantine for corrupted files: deserialization failure is not handled at the
file level, and `GetJsonConfig` simply returns a fresh instance when a file is missing/corrupt.
The project history shows a `92c54cb` commit ("backup of the malformed json file ... when
deserialization fails"), so backup logic exists in some form — but the target (3.2) formalizes
create/quarantine/regenerate.

### 3.1.3 Honest assessment

- OK: separation of dev config vs user settings per element; hot-reload via events; JSON-schema
  embedding; per-instance folders.
- Weak: **global static `Constants`** (not host-owned, not `IConfiguration`), **Newtonsoft-only**
  (no `System.Text.Json`/YAML), no `IOptions`/`IOptionsMonitor`, corrupted-file handling is
  ad-hoc, `Task.Run` fan-out for config events is fire-and-forget (unobserved exceptions), and
  `Mono.Options` is used for the `-c/--constants` CLI flag. Also `UpdateConfig` fires subscribers
  on raw `Task.Run` without `ConfigureAwait(false)`.

The target below fixes all of these by adopting the Modular Configuration System from the spec.

---

## 3.2 Target state (the Modular Configuration System — per spec)

This is the design in `.NET-Config-System.md`, made concrete and grounded. Implement it in a
**new `Xpleria.LightFrame.Configuration` package** (net8.0;net10.0) so existing consumers keep
the old store model while new ones opt in.

### 3.2.1 `IConfigRoot` (host-owned)

The host defines the single absolute config root before building the DI container. Note the
spec's member is `Path` — `System.IO.Path` conflicts with `IConfiguration`, so prefer a
property named `RootPath` that returns the full path; keep the interface minimal:

```csharp
namespace Xpleria.LightFrame.Configuration;

public interface IConfigRoot
{
    string RootPath { get; }
}

public sealed class ConfigRoot : IConfigRoot
{
    public string RootPath { get; }
    public ConfigRoot(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        RootPath = System.IO.Path.GetFullPath(path);
    }
}
```

The host publishes the root from CLI/env/config (Level 3.4), and no component ever sees the
absolute path.

### 3.2.2 `IComponentConfig` (self-description)

Each component declares its relative path, section name, settings type, defaults, and format:

```csharp
public enum ConfigFileFormat { Json, Yaml }  // extensible

public interface IComponentConfig
{
    string RelativePath { get; }        // e.g. "user/user-settings"  -> .json/.yaml appended
    string SectionName { get; }         // configuration section for IOptions binding
    Type SettingsType { get; }          // strongly-typed settings POCO
    object CreateDefaultInstance();
    ConfigFileFormat Format { get; }
}
```

Example:

```csharp
public sealed class UserSettings
{
    public string Theme { get; set; } = "Dark";
    public string Language { get; set; } = "en-US";
}

public sealed class UserSettingsConfig : IComponentConfig
{
    public string RelativePath => "user/user-settings";
    public string SectionName   => "UserSettings";
    public Type SettingsType    => typeof(UserSettings);
    public object CreateDefaultInstance() => new UserSettings();
    public ConfigFileFormat Format => ConfigFileFormat.Json;
}
```

### 3.2.3 File lifecycle manager (create / quarantine / regenerate)

Replaces the ad-hoc missing-file/corrupt handling with the spec's create–validate–quarantine–regenerate:

1. Resolve `RootPath/RelativePath`; create the directory.
2. If the file is missing → write defaults.
3. If it fails to deserialize → move to `{path}.bad.{ext}` (overwrite) → write defaults.

```csharp
public sealed class ConfigLifecycleManager
{
    private readonly IConfigRoot _root;
    private readonly JsonSerializerOptions _json = new()
        { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public string EnsureValidConfigFile(IComponentConfig component)
    {
        var path = System.IO.Path.Combine(_root.RootPath, component.RelativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        if (!File.Exists(path)) { WriteDefaults(path, component); return path; }
        if (!TryDeserialize(path, component.SettingsType, component.Format))
        {
            File.Move(path, path + ".bad" + Extension(component.Format), overwrite: true);
            WriteDefaults(path, component);
        }
        return path;
    }

    private bool TryDeserialize(string p, Type t, ConfigFileFormat f) { /* STJ/YamlDotNet */ }
    private void WriteDefaults(string p, IComponentConfig c)
        => File.WriteAllText(p, Serialize(c.CreateDefaultInstance(), c.SettingsType, c.Format));
}
```

> **Correction to the earlier version of this doc:** it shipped this class with
> `throw new NotImplementedException("Add YamlDotNet package...")` bodies. Those are not real;
> wire them to actual `System.Text.Json` (JSON) and `YamlDotNet 18.1.0` (YAML) before shipping.

### 3.2.4 Load → bind to `IOptions`

After the lifecycle manager guarantees a valid file, load it into `IConfiguration` and bind:

```csharp
// in host startup, after registering IConfigRoot + all IComponentConfig singletons:
using var interim = services.BuildServiceProvider();
var root = interim.GetRequiredService<IConfigRoot>();
var lifecycle = new ConfigLifecycleManager(root);

foreach (var component in interim.GetServices<IComponentConfig>())
{
    var path = lifecycle.EnsureValidConfigFile(component);
    builder.Configuration.AddJsonFile(path, optional: false, reloadOnChange: true); // or AddYamlFile
    builder.Services.AddOptions(component.SettingsType)
        .Bind(builder.Configuration.GetSection(component.SectionName))
        .ValidateDataAnnotations()
        .ValidateOnStart();
}
```

- **Static** consumers use `IOptions<TSettings>`.
- **Runtime-reload** consumers use `IOptionsMonitor<TSettings>` / `IOptionsSnapshot<TSettings>`
  (driven by `reloadOnChange: true`).

### 3.2.5 YAML support (optional)

Keep YAML behind the new `Xpleria.LightFrame.Configuration.Yaml` extension (`YamlDotNet 18.1.0`)
with `AddYamlFile(...)` provider extensions mirroring the JSON ones, so core stays JSON-only and
light.

### 3.2.6 CLI (`System.CommandLine` replaces `Mono.Options`)

The config-root flag moves to `System.CommandLine 2.0.12`:

```csharp
var configRoot = new Option<string>("--config-root") { Description = "Config root folder" };
var rootCommand = new RootCommand("LightFrame application");
rootCommand.AddOption(configRoot);
rootCommand.SetHandler(ctx => { /* set builder.Configuration["ConfigRoot"] = ctx.ParseResult.GetValueForOption(configRoot); */ }, configRoot);
```

---

## 3.3 Migration path (existing store model → modular system)

1. **Add the new `Xpleria.LightFrame.Configuration` package** (net8.0;net10.0) with
   `IConfigRoot`, `IComponentConfig`, `ConfigLifecycleManager`, JSON/YAML providers — all new,
   additive.
2. **Introduce `IApplicationContext.Root`** (an `IConfiguration`) in the abstractions package and
   have `BaseApplication` build it from the config root + the existing store files. Existing
   modules keep reading `DevConfigStore`/`UserSettingsStore` until they migrate to `IOptions`.
3. **Deprecate (not delete) the static `Constants` sink.** New code reads folder layout from the
   new `Configuration` package; `Constants` stays `[Obsolete]` for compat, then is removed once
   consumers migrate.
4. **Migrate `Mono.Options` flags** (`-c/--constants`, `-i/--instance`) to `System.CommandLine` or
   `IConfiguration` command-line provider.
5. **Migrate serialization** to `System.Text.Json` for the new model. Keep
   `Xpleria.LightFrame.NewtonsoftJson` as a compat package only (the legacy store).
6. **Web integration** later reads settings via `IOptionsMonitor` instead of the store (see
   Level 6 `SettingsHub`).

---

## 3.4 Verification checklist

- [ ] New `Xpleria.LightFrame.Configuration` package exists; `IConfigRoot`, `IComponentConfig`,
      `ConfigLifecycleManager`, `ConfigFileFormat` compile with real (non-throwing) serializers.
- [ ] Missing file → created with defaults in the configured format.
- [ ] Corrupt file → renamed to `.bad.{ext}` → regenerated.
- [ ] `--config-root` (System.CommandLine) + env fallback determine the root; components never
      see the absolute path.
- [ ] `IOptions<T>` static and `IOptionsMonitor<T>` reload both work against a changed file.
- [ ] Optional YAML extension package (`YamlDotNet`) adds an `AddYamlFile` provider.
- [ ] Existing store-based consumers still build via the compat `NewtonsoftJson` path.