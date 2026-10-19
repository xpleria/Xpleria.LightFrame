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
**new `Xpleria.LightFrame.Configuration` package** (net8.0;net10.0) so existing consumers keep the
old store model while new ones opt in.

> **Owner decision (2026-10-19; clarified 2026-10-19):** JSON is the only currently implemented
> format. `ConfigFileFormat` remains the public extension point; its unimplemented YAML member has
> been removed. Revisit the extension contract before 1.0; do not treat older YAML examples as
> current implementation scope.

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

Each component declares its relative path, section name, settings type, defaults, and format.
`SchemaResourceName` defaults to `null`; when supplied, it names an embedded JSON resource in the
assembly that contains the config implementation. An absent resource contributes no schema; a
present resource must pass JSON Schema dialect validation or fails discovery with component/resource context.

```csharp
public enum ConfigFileFormat { Json }  // additional formats require a reviewed API extension

public interface IComponentConfig
{
    string RelativePath { get; }        // e.g. "user/user-settings" -> .json appended
    string SectionName { get; }         // configuration section for IOptions binding
    Type SettingsType { get; }          // strongly-typed settings POCO
    object CreateDefaultInstance();
    ConfigFileFormat Format { get; }
    bool ReloadOnChange { get; }        // true => IOptionsMonitor; false => IOptions<T> snapshot
    bool UserEditable { get; }          // may the SettingsHub write this? default false (3.2.7)
    string? SchemaResourceName => null; // optional manifest resource in this config's assembly
}

// Typed form used by the reflection-free registration path (3.2.4(a)).
public interface IComponentConfig<TSettings> : IComponentConfig
    where TSettings : class, new()
{
    new TSettings CreateDefaultInstance();
}
```

Example:

```csharp
public sealed class UserSettings
{
    public string Theme { get; set; } = "Dark";
    public string Language { get; set; } = "en-US";
}

public sealed class UserSettingsConfig : IComponentConfig<UserSettings>
{
    public string RelativePath => "user/user-settings";
    public string SectionName   => "UserSettings";
    public Type SettingsType    => typeof(UserSettings);
    public UserSettings CreateDefaultInstance() => new();
    object IComponentConfig.CreateDefaultInstance() => this.CreateDefaultInstance();
    public ConfigFileFormat Format => ConfigFileFormat.Json;
    public bool ReloadOnChange => true;   // browser edits should take effect live
    public bool UserEditable => true;     // this is a user-settings section the hub may write
    public string? SchemaResourceName => "MyApp.Config.UserSettings.schema.json";
}
```

### 3.2.3 File lifecycle manager (create / quarantine / regenerate — per section)

Replaces the ad-hoc missing-file/corrupt handling with the spec's create–validate–quarantine–regenerate,
but **per section, not per file** — because several components may share one file (3.2.8).

1. Resolve `RootPath/RelativePath` **once per distinct `(path, format)` pair**; create the directory.
2. If the file is missing → write defaults **for every component that owns that path** (each merging
   its own top-level section).
3. Inspect **each owner's section independently** and classify it:
   - **Absent** — the section is not in the file at all (a newly added component, or an upgrade).
     This is **normal, not corruption**: write the defaults for that section silently, with **no**
     `.bad` quarantine.
   - **Valid** — present and binds to `SettingsType`. Leave it.
   - **Unbindable** — present but cannot bind (wrong type/shape). Only *this* is corruption.
4. If the whole file is unparseable (not valid JSON), quarantine the whole file to
   `{path}.bad.{ext}` (preserving *all* data for manual recovery) and regenerate every section.
5. If only some sections are unbindable: quarantine a copy to `.bad.{ext}` **and merge** — rebuild the
   document from the good sections, replacing only the failing ones with defaults. **Never write a
   file that drops sections that were valid.**

```csharp
public sealed class ConfigLifecycleManager
{
    private readonly IConfigRoot _root;

    // One call per DISTINCT relative path, with every component that shares it.
    public string EnsureValidConfigFile(IReadOnlyList<IComponentConfig> owners)
    {
        var component = owners[0];
        var path = Path.Combine(_root.RootPath, component.RelativePath + Extension(component.Format));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        if (!File.Exists(path)) { WriteDefaults(path, owners); return path; }

        var doc = TryParse(path);                               // JSON root; null if unparseable
        if (doc is null)
        {
            File.Move(path, path + ".bad" + Extension(component.Format), overwrite: true); // whole file bad
            WriteDefaults(path, owners);
            return path;
        }

        var repaired = false;
        foreach (var owner in owners)                        // per-section inspection
        {
            switch (InspectSection(doc, owner))              // Absent | Valid | Unbindable
            {
                case SectionState.Valid:
                    continue;

                case SectionState.Absent:
                    // New component / upgrade: section not written yet — defaults, NO quarantine.
                    WriteDefaultSection(doc, owner);         // e.g. doc[owner.SectionName] = defaults
                    repaired = true;
                    break;

                case SectionState.Unbindable:
                    // Present but cannot bind to SettingsType => genuinely corrupt section.
                    File.Copy(path, path + ".bad" + Extension(owner.Format), overwrite: true);
                    WriteDefaultSection(doc, owner);
                    repaired = true;
                    break;
            }
        }

        if (repaired) { WriteAtomic(path, doc, component.Format); }
        return path;
    }

    // … TryParse / InspectSection (Absent|Valid|Unbindable) / WriteDefaultSection /
    //   WriteDefaults(merges all sections) / WriteAtomic
}
```

> The earlier draft's `EnsureValidConfigFile(IComponentConfig)` validated with a single `SettingsType`
> and, on failure, moved the whole file aside and rewrote defaults — which would **delete every other
> component's section in the same file**, and would also treat a **newly added** component (section
> legitimately absent) as corruption. Validation and repair are per-section, and only a
> *present-but-unbindable* section is quarantined; the whole-file quarantine is the fallback only when
> the document itself cannot be parsed. Wire the lifecycle to `System.Text.Json` (JSON) before
> shipping — no `NotImplementedException` stubs. Additional formats are future extensions, not part
> of the current implementation scope.

### 3.2.4 Load → add files to `IConfiguration`, then bind to `IOptions`

> **Corrections to the earlier draft.** `services.BuildServiceProvider()` mid-startup is an
> anti-pattern (it builds a *second* container, duplicates singletons, and disposes them
> independently of the host). And `AddOptions(Type)` is **not a real API** — `AddOptions` is
> generic (`AddOptions<TSettings>()`), so binding by a runtime `Type` needs either a generic helper or
> reflection. Also: **`IConfiguration` is built before the DI container**, so the config root and
> the component-config list must be obtainable without resolving from a provider.

**Where the root comes from:** `builder.Configuration["config-root"]` (CLI / env / appsettings) —
not from DI. `IConfigRoot` may *also* be registered as a singleton for consumers, but the lifecycle
manager needs the value before the container is built.

**(a) Preferred — typed, reflection-free.** Give components a generic registration helper that both
publishes the metadata and wires the typed binding (extend `IComponentConfig` to
`IComponentConfig<TSettings>`):

```csharp
public static IServiceCollection AddComponentConfig<TSettings>(
    this IServiceCollection services, IComponentConfig<TSettings> cfg)
    where TSettings : class, new()
{
    services.AddSingleton<IComponentConfig>(cfg);
    services.AddOptions<TSettings>()
        .BindConfiguration(cfg.SectionName)      // Microsoft.Extensions.Options.ConfigurationExtensions
        .ValidateDataAnnotations()
        .ValidateOnStart();
    return services;
}
```

**(b) If components expose only non-generic `IComponentConfig`**, enumerate the **descriptors** off
the `IServiceCollection` (do not build a provider) and bind by reflection:

```csharp
// Enumerate BEFORE building the host — inspect descriptors, never resolve.
// (Under 3.2.9(a) this includes module-declared configs, because they are registered at host level.)
var descriptors = builder.Services
    .Where(d => d.ServiceType == typeof(IComponentConfig))
    .ToList();

static IComponentConfig? ToConfig(ServiceDescriptor d) => d switch
{
    { ImplementationInstance: IComponentConfig c } => c,                       // registered as an instance
    { ImplementationType: { } t } => (IComponentConfig)Activator.CreateInstance(t)!,  // materialise a copy
    _ => null,   // AddSingleton<IComponentConfig>(sp => …) — cannot be read before Build()
};

var resolved = descriptors.Select(ToConfig).ToList();

// Count the nulls directly — `descriptors.Count - resolved.Count` is always 0 because the nulls
// stay in the list (this is the bug the earlier draft had: the check could never fire).
if (resolved.Any(c => c is null))
{
    throw new InvalidOperationException(
        "IComponentConfigs must be registered as instances or types (see 3.2.9), not factories — " +
        "they must be readable before the host is built.");
}

var configs = resolved.Select(c => c!).ToList();   // no nulls past this point

var root = new ConfigRoot(builder.Configuration["config-root"]!);
var lifecycle = new ConfigLifecycleManager(root);

// Group by (RelativePath, Format): one file may carry several components' sections (3.2.8). Different
// future formats would use distinct files; currently JSON is the only supported format.
foreach (var group in configs.GroupBy(c => (c.RelativePath, c.Format)))
{
    var owners = group.ToList();
    var path = lifecycle.EnsureValidConfigFile(owners);     // per-section inspect/repair (absent ≠ corrupt)
    builder.Configuration.AddJsonFile(path, optional: false, reloadOnChange: owners.Any(o => o.ReloadOnChange));
    foreach (var component in owners)
    {
        BindByType(builder.Services, component.SettingsType, builder.Configuration.GetSection(component.SectionName));
    }
}

// `AddOptions(Type)` does not exist; the generic Configure<TSettings>(IConfiguration) overload does.
static void BindByType(IServiceCollection services, Type settingsType, IConfigurationSection section)
{
    var method = typeof(OptionsConfigurationServiceCollectionExtensions)
        .GetMethods()
        .Single(m => m.Name == nameof(OptionsConfigurationServiceCollectionExtensions.Configure)
                     && m.IsGenericMethodDefinition
                     && m.GetParameters() is [{ ParameterType: var s }, { ParameterType: var c }]
                     && s == typeof(IServiceCollection) && c == typeof(IConfiguration))
        .MakeGenericMethod(settingsType);
    method.Invoke(null, [services, section]);
}
```

> The reflection in (b) is **not trim/AOT-safe**; prefer (a) when you control the settings type.

**Binding semantics (unchanged, and worth stating):**

- **Static** consumers use `IOptions<TSettings>` — a singleton snapshot, no reload.
- **Runtime-reload** consumers use `IOptionsMonitor<TSettings>` (change notifications) or
  `IOptionsSnapshot<TSettings>` (per-scope recompute) — both require `reloadOnChange: true` on the
  provider for that file. A component that sets `ReloadOnChange = false` must use `IOptions<T>`.

### 3.2.5 Optional format extensions (deferred)

The current public `ConfigFileFormat` enum exposes only JSON. The enum is a future API extension
point, not a runtime format-registration mechanism. YAML remains unsupported and its package is not
planned for the current lifecycle. Revisit the format-extension contract before 1.0; add another
enum value and optional package only when a real consumer can validate read, write, repair, and
reload end to end.

### 3.2.6 CLI (`System.CommandLine` replaces `Mono.Options`)

The config-root flag moves to `System.CommandLine 2.0.x`. **Note the 2.0 API:** since the betas,
`SetHandler` → `SetAction`, `AddOption` → `Options.Add`, and value lookup is
`parseResult.GetValue(option)` (the older `GetValueForOption`/`GetValueForArgument` are gone):

```csharp
var configRoot = new Option<string>("--config-root") { Description = "Config root folder" };
var rootCommand = new RootCommand("LightFrame application");
rootCommand.Options.Add(configRoot);
rootCommand.SetAction(parseResult =>
{
    // e.g. builder.Configuration["config-root"] = parseResult.GetValue(configRoot);
});
```

### 3.2.7 The write path (how UI edits get written back) and schemas

The earlier draft described only *reading* config. The headline feature — "dual JSON config with
hot reload" edited from the browser — needs an explicit **write path**, and the `SettingsHub`
mechanism it replaces has two pieces the target must not silently drop: **embedded JSON schemas**
and **partial updates**.

**Today** (`SettingsHub.UpdateSettings`): the browser sends `(fullyQualifiedName, settingsString)`;
the hub does `store.List[key].UpdateConfig(settingsString)`, which calls
`JsonConvert.PopulateObject(settingsString, this)` — a **merge into the existing object** — then
fires `ConfigUpdated` on a fire-and-forget `Task.Run` that rewrites the whole file. `GetSchemaList()`
returns each config's embedded JSON-schema text so the UI can render a form.

**Target** — decide and write down all three:

1. **Partial update semantics (`PopulateObject` replacement).** System.Text.Json has **no
   `PopulateObject`**. To keep the "merge only the fields the browser sent" behavior you must pick
   one and implement it, **with explicit array and null rules**:
   - (recommended) **`JsonNode` merge** — deserialize the incoming payload to a `JsonNode`, deep-merge
     it into a `JsonNode` of the current file, then write the merged result.
   - or **full replace** — `JsonSerializer.Deserialize<TSettings>(payload)` and write the whole POCO.
     Simpler, but the browser must send a complete object, and default values for omitted fields are
     lost. If you choose this, say so — it is a wire-contract change.

   **Merge semantics (must be written down — the naive "deep merge" is ambiguous):**
   - **Objects:** merge recursively by property name; a property absent from the payload keeps its
     current value.
   - **Arrays:** **replace the whole array** with the payload's array. This matches Newtonsoft's
     `PopulateObject` behavior (it does not concatenate or element-merge) and is what the TS client
     expects today. Do *not* index-merge.
   - **`null`:** the legacy config used `NullValueHandling.Ignore`, so `PopulateObject` **ignored**
     nulls and kept the existing value. Mirror that — `null` in the payload is a **no-op**, not a
     "set to null / delete". If a client needs to clear a value it must send the type's empty/default
     value (or you introduce an explicit delete op, which is a wire-contract change).
   - **Missing root:** an empty/`{}` payload is a no-op.
   - **Type mismatch:** payload type incompatible with the settings property → reject the whole update
     (do not partially apply) and return a structured error to the hub.
2. **Schemas.** Preserve hand-authored JSON Schemas through optional `IComponentConfig.SchemaResourceName`
   metadata. The resource name is resolved in the assembly containing the config implementation. If
   no resource is named or the optional resource is absent, it is omitted from discovery; a present
   invalid JSON Schema fails fast under the selected dialect with component/resource context. Draft
   2020-12 is the fallback when `$schema` is absent. Schema semantics are checked against that
   dialect, not merely parsed as JSON. `SettingsHub.GetSchemaList()` includes only `UserEditable`
   component schemas, keyed by `SettingsType.FullName`, alongside legacy schemas, without making the
   Configuration package depend on the legacy store. Automatic schema generation and broader provider
   abstractions are deferred.
3. **Write-back, locking, and reload.** Browser edits must land in the file the host watches:
   - **Write lock (defined here — 3.2.9 refers to this).** A hub update is a **read-modify-write**:
     read the file, merge, write it back. Two concurrent updates (two browser sessions, or a hub
     update racing the lifecycle manager) would lose one another's changes. Guard **every** write to a
     config file — hub edits and lifecycle repairs alike — with a lock keyed by the resolved absolute
     path:
     - in-process: a `ConcurrentDictionary<string, SemaphoreSlim>` (one `SemaphoreSlim(1,1)` per path);
     - cross-process (two instances on one root, or a tool editing the file): an OS file lock on a
       sibling `{path}.lock` opened `FileShare.None`, or the same per-instance lock discipline as 5.2.
     Hold the lock for the whole read-merge-write, not just the write.
   - **Validate before writing.** After merging, re-validate the merged document against
     `SettingsType` and reject the update if it does not bind — this is exactly how "type mismatch
     rejects the whole update, no partial apply" (item 1) is enforced. Do not write a document you
     cannot re-read.
   - Write via the same `ConfigLifecycleManager` (atomic replace: temp file + `File.Move(overwrite)`),
     while holding the lock above.
   - With `reloadOnChange: true` the file watcher then raises `IOptionsMonitor.OnChange`, and the
     `SettingsHub` re-broadcasts `SettingsUpdated` — replacing the `Task.Run` fan-out.
   - Never rewrite the file on the raw `Task.Run` path (unobserved exceptions; 3.1.3).
   The hub write path therefore becomes: `UpdateSettings` → acquire lock → read → merge → validate →
   atomic write → release → file watcher → `IOptionsMonitor` → push. This is the concrete answer to
   "how do UI edits get written back."
4. **Whitelist of UI-editable components.** The hub must only accept writes for components that opt
   in — never for arbitrary keys. Today `SettingsHub.UpdateSettings` only touches
   `UserSettingsStore`, so dev config is implicitly safe; a unified metadata type loses that
   guarantee. Add an explicit flag (`bool UserEditable` on `IComponentConfig`, or a separate
   `IUserSettingsConfig`) and have the hub reject unknown names, unknown sections, and any component
   whose flag is false. Being on the write path is a privilege; default it **off** and opt in per
   component. This also closes the "browser edits a dev-config section" hole.

### 3.2.8 Multiple components on the same relative path (merge)

`.NET-Config-System.md` §1 says: *"Same relative paths multiple components or modules, these then
get merged via a smart mechanism."* The earlier draft's `IComponentConfig` + per-component
`AddJsonFile` loop **ignores this** — two components declaring `RelativePath = "user/user-settings"`
would register the same file twice, and their `SectionName`s would simply coexist as disjoint
sections rather than being merged.

Decide the behavior explicitly. Recommendation: keep the file single and let **`SectionName` be the
merge boundary** — N components may share one file, each owning its own top-level section; the
lifecycle manager creates/repairs the file **once per distinct `(RelativePath, Format)`** (deduplicate
by resolved absolute path before writing), and each component binds its own section. **`Format` is part
of the identity**: `user/settings` as JSON and a future supported format would be different files and must
never be merged. If two components declare the *same* `(RelativePath, Format, SectionName)`, that is a
conflict: fail fast at startup with a clear message rather than last-writer-wins. If instead you intend same-relative-path to mean
"merge these POCOs into one section," specify the merge precedence (registration order) — but the
section-per-component model is simpler and matches the Options pattern.

### 3.2.9 Module-owned config vs per-module DI isolation (the bridge)

**The conflict.** 3.2.4 enumerates `IComponentConfig` from `builder.Services` descriptors *before* the
host is built. But modules and plugins register their services inside their **own module-scoped**
`ServiceCollection` (Level 2.2.B deliberately preserves that isolation), and that happens during the
module's `InitAsync` — *after* the host is built and after `IConfiguration` already exists. So:

- an `IComponentConfig` added by a module's `ConfigureServices` **never appears** in the host's
  descriptors, and its file is never created/bound;
- options bound in the host container are **not visible** inside a module's separate provider.

Without a defined bridge, config for module-owned settings simply does not work. Pick one of these:

> **Timing:** whichever you pick, this runs in the **compose phase** (Level 1.2.1) — before
> `builder.Build()`. That is the only moment at which the scan, the config registration, and the
> `IConfiguration` file list can be assembled together.

**(a) Host-tier declaration (recommended, simplest).** All `IComponentConfig`s are registered into the
**host** collection before build — extend the assembly scan (`AddModulesAndPlugins`) to find
`IComponentConfig` implementations alongside `IModule`/`IComponent`/`IPlugin`. Module
`ConfigureServices` may *consume* options but must not add new `IComponentConfig`. Result: one
`IConfiguration`, one lifecycle pass, all files created up front. Document this as a rule ("component
config is declared at host level") — it is the least surprising and avoids two configuration graphs.

**Register configs as *instances*, not as implementation types.** The existing scan does
`AddSingleton(typeof(TType), implType)`, which leaves `ImplementationInstance` **null** — and 3.2.4(b)
enumerates `d.ImplementationInstance`. So a scan-registered `IComponentConfig` would be silently
skipped. For configs the scan must **instantiate at scan time** and register the instance:

```csharp
// In the scan, for IComponentConfig only: materialise now so descriptors carry ImplementationInstance.
services.AddSingleton(typeof(IComponentConfig), Activator.CreateInstance(type)!);
```

That is safe because `IComponentConfig` is a stateless metadata object (a parameterless ctor is the
contract), and the reflection cost is already accepted — scanning is not AOT-safe anyway (2.2.E).
The typed `AddComponentConfig<TSettings>` helper (3.2.4(a)) cannot be called by the scan (the settings
type is only known at runtime), so scan-discovered configs use the 3.2.4(b) reflection binding path.
Both paths must produce a descriptor whose `ImplementationInstance` is set.

> **One caveat, and it is why "stateless" is a rule and not a nicety.** For a *type*-registered
> config, 3.2.4(b)'s `Activator.CreateInstance` materialises a **second instance** — the one the scan
> reads is not the one DI later builds. That is harmless only while configs carry no mutable state and
> no constructor dependencies (they must have a parameterless ctor anyway). If a config ever needs
> either, register the **instance** (`services.AddSingleton<IComponentConfig>(cfg)`) so exactly one
> object exists, and keep constructor injection out of `IComponentConfig`.

**(b) Module-tier configuration (needed only if module-local settings are a real requirement).** Each
module builds its own configuration alongside its own provider, from the same root:

```csharp
protected override Task OnStartHostAsync(CancellationToken ct)
{
    var services = new ServiceCollection();

    // Same IConfigRoot, same files: build a module-local IConfiguration.
    var root = this.ApplicationContext.ServiceProvider.GetRequiredService<IConfigRoot>();
    var moduleConfig = new ConfigurationBuilder()
        .AddConfiguration(this.ApplicationContext.Root)   // inherit host config (env/appsettings)
        .AddJsonFile(Path.Combine(root.RootPath, "…"), optional: false, reloadOnChange: true)
        .Build();

    services.AddSingleton<IConfiguration>(moduleConfig);
    services.AddOptions();                                // so IOptions<T>/IOptionsMonitor<T> resolve here
    // …module's AddComponentConfig<T>(…) / ConfigureServices…

    this.ConfigureBaseServices(services);
    this.ServiceProvider = services.BuildServiceProvider();
    return Task.CompletedTask;
}
```

The module then runs the **same 3.2.4 sequence against its own collection** — enumerate the
`IComponentConfig`s it added, run the lifecycle manager over their files, `AddJsonFile(...)`, bind
`IOptions<T>` into *its* provider. It also needs its own `ConfigLifecycleManager` (3.2.3) so a module
file is created/repaired on module start; the shared write lock (3.2.7) keeps that safe against a
concurrent host write.

**Whatever you choose, state the three consequences explicitly:**

1. **One writer.** All tiers read the same files under `IConfigRoot`; writes go only through the shared
   `ConfigLifecycleManager` under a write lock (Level 3.2.7), so a module flush cannot clobber
   host-owned sections.
2. **No cross-container `IOptions` sharing.** `IOptions<T>` resolved in the host provider is a
   *different instance* from the one in a module provider. A component must resolve options from the
   provider it was configured with (`SetServiceProvider`), not from a captured host instance. If both
   tiers need a value, both bind the same file — values agree, and `IOptionsMonitor` gives each tier
   its own change callback.
3. **Discovery order.** Under (a) the host sees every config before the module runs; under (b) the
   module's config is created later, so its files are lifecycle-checked on module start — do not
   assume the host has already repaired them.

> This section is a hard prerequisite for 3.2.4 to be correct; the earlier draft assumed module
> configs were visible to the host, which per-module isolation makes false.

---

## 3.3 Migration path (existing store model → modular system)

### 3.3.0 Config data migration (existing files → per-component files)

The plan cannot move to per-component relative-path files without saying what happens to existing
`dev-config.json` / `user-settings.json` stores. Today those files are **keyed by
assembly-qualified name** (`JsonConfig.GetJsonConfig` matches `AssemblyQualifiedName`, first char
lower-cased), which the journal already flags as fragile. Add an explicit migration step:

1. **Ship a one-time migrator** that, on first run under the new system, reads the legacy
   `ConfigStore` (`dev-config.json` + `user-settings.json`) and writes each entry into the new
   per-component file at `RootPath/{RelativePath}`, mapping by the component's settings type.
   **The legacy shape it must read** (verified in the repo): a `list` object keyed by
   **assembly-qualified name**, whose values are re-materialised through `JsonConfigConverter`
   (`ConfigStore.List` is `IDictionary<string, IJsonConfig>` with
   `[JsonProperty(ItemConverterType = typeof(JsonConfigConverter))]`, and the converter derives the CLR
   type from the reader *path* — `list['…']`):

   ```json
   {
     "list": {
       "xpleria.Example.Module.SelfHost.Config.ExampleDevConfig, Xpleria.Example.Module.SelfHost, Version=0.1.2.0, Culture=neutral, PublicKeyToken=null": {
         "anotherParameter": "another value",
         "configParameter": "some-value"
       }
     }
   }
   ```

   That key is the fragility the migrator exists to remove: the version segment changes on every
   release.
2. **Match keys robustly.** The legacy key is the assembly-qualified name; assembly *version* and
   *culture* change across upgrades, so match on **`FullName` first**, then on the
   assembly-simple-name + type-name prefix (the same two-step the current `GetJsonConfig` attempts) —
   never on the raw AQN. Log every unmatched legacy key rather than dropping it silently.
3. **Idempotency + backup.** Run once (a marker file or a config-version key), leave the legacy
   files in place (rename to `*.migrated`) so a rollback is possible.
4. **Version the format now.** The journal's open question ("how should config versioning and
   migration be implemented?") should be answered here: put a `configVersion` in the root (or per
   file) and gate future migrations on it. Without this, the "same type renamed later" problem
   simply reappears in the new layout.
5. **Test it** (Level 8): a fixture legacy store → assert each component file is created with the
   expected values, unmatched keys are reported, and re-running is a no-op. **The fixture lives under
   `test/` (Level 8.F), not `examples/`** — it is intentionally stale data, and an `examples/` home
   invites someone to "fix" it. **The checked-in example stores cover nothing:** every
   `examples/**/Config/*.json` is `{ "list": {} }`. The only non-empty one found is *generated output*
   under `examples/App/Xpleria.ExampleApp/bin/Debug/net8.0/Config/debug/dev-config.json` — i.e. written
   at runtime by the app, not a fixture. The migrator fixture must therefore be built from the real
   shape above.
6. **Decide what happens to the `Config/{instance}` layout, including the `default` folder.**
   *(Correcting a misreading of the examples.)* `Config/default/*.json` in the Cloud example is **not a
   "defaults" layer** — it is the **instance folder**: `BaseApplication.ConfigFolderPath` is
   `ConfigFolderBasePath / ConfigFolderName / InstanceFolderName`, `ConfigFolderName` defaults to
   `"Config"`, and when no `--instance` is passed `Constants.GetInstance` returns `"default"`. (The App
   example passes `--instance=debug` in `launchSettings.json`, which is exactly why its output lands in
   `Config/debug/`.) So:
   - The **sibling** `Config/dev-config.json` and `Config/user-settings.json` (directly under `Config/`)
     are **never read** by the app — dead duplicates sitting in the config root.
   - The new layout keeps a per-instance concept, so decide explicitly whether "default" remains the
     instance name or becomes a genuine fallback layer, and state how the migrator treats a store it
     finds in the un-namespaced location (ignore it, or migrate it into the `default` instance).

### 3.3.1 Ordered steps

1. **Design the config root + write path first (before Phase 1).** Because the generic host owns
   `IConfiguration`, decide — before hosting is rewritten — (a) where the root is read from
   (CLI/env/appsettings), (b) that the root/config list are available without a DI provider, and
   (c) the write path (3.2.7). Otherwise Phase 1 has to be revisited.
2. **Add the new `Xpleria.LightFrame.Configuration` package** (net8.0;net10.0) with
   `IConfigRoot`, `IComponentConfig`, `ConfigLifecycleManager`, JSON provider — all new,
   additive.
3. **Introduce `IApplicationContext.Root`** (an `IConfiguration`) in the abstractions package and
   have `BaseApplication` build it from the config root + the existing store files. Existing
   modules keep reading `DevConfigStore`/`UserSettingsStore` until they migrate to `IOptions`.
4. **Deprecate (not delete) the static `Constants` sink.** New code reads folder layout from the
   new `Configuration` package; `Constants` stays `[Obsolete]` for compat, then is removed once
   consumers migrate.
5. **Migrate `Mono.Options` flags** (`-c/--constants`, `-i/--instance`) to `System.CommandLine` or
   `IConfiguration` command-line provider.
6. **Migrate serialization** to `System.Text.Json` for the new model. Keep
   `Xpleria.LightFrame.NewtonsoftJson` as a compat package only (the legacy store).
7. **Run the config data migration** (3.3.0) so existing `dev-config.json`/`user-settings.json`
   values carry over to the per-component files.
8. **Web integration** later reads settings via `IOptionsMonitor` instead of the store (see
   Level 6 `SettingsHub`).
9. **Classify the `ElementConfig` family from the config side** — the mirror of Level 1.2.3.
   Recommended default (**owner may override**): all **broken deliberately**.
   - `IElementConfig` — the dev/user **pair** (`IJsonConfig DevConfig` / `IJsonConfig UserSettings`):
     **broken**. The pair becomes **two** `IComponentConfig` registrations (3.2.9); a component with no
     user-editable settings registers its dev config as `UserEditable => false`, and the settings-hub
     whitelist keeps it out of UI writes.
   - `ComponentConfig<TDevConfig, TUserSettings>` — **broken**; same split.
   - `JsonConfig` — **broken**: it is Newtonsoft-based, and Level 10 refuses to carry Newtonsoft compat
     machinery. Its `GetJsonConfig` AQN-keyed lookup is precisely what the 3.3.0 migrator replaces.
   - `IElement.ElementConfig` — **dropped**; the target element contract has no config property.
   The checked-in consumers are the **examples** (`ExampleSelfHostModule` overrides `ElementConfig` with
   `ComponentConfig<ExampleDevConfig, EmptyJsonConfig>`, and `ExampleDevConfig : JsonConfig`). Under the
   **Examples policy** they get the minimal compiling edit; the before/after snippet is in Level 1.2.3.

---

## 3.4 Verification checklist

- [ ] New `Xpleria.LightFrame.Configuration` package exists; `IConfigRoot`, `IComponentConfig`,
      `ConfigLifecycleManager`, `ConfigFileFormat` compile with real (non-throwing) serializers.
- [ ] Config root + write path designed **before** hosting (Phase 1), not retrofitted.
- [ ] Missing file → created with defaults in the configured format.
- [ ] Corrupt file → renamed to `.bad.{ext}` → regenerated **per section**; an **absent** section gets
      defaults with no quarantine (absent ≠ corrupt).
- [ ] Configs are registered as **instances** (or types), not factories, so 3.2.4 can read them
      pre-`Build()`; factory-registered configs fail fast.
- [ ] Legacy `dev-config.json`/`user-settings.json` values migrate to per-component files; unmatched
      keys are reported; re-running the migrator is a no-op; a `configVersion` is recorded.
- [ ] `--config-root` (System.CommandLine `SetAction`/`Options.Add`) + env fallback determine the
      root; components never see the absolute path.
- [ ] `IOptions<T>` static and `IOptionsMonitor<T>` reload both work against a changed file.
- [ ] Partial updates preserve `PopulateObject` semantics (documented choice: `JsonNode` merge with
      array-replace / null-no-op, or full replace), are **serialized under a write lock**, and are
      **validated against `SettingsType` before writing**; the schema list is served from the new
      metadata; only `UserEditable` components are writable.
- [ ] Multiple components sharing one relative path are handled — keyed by **`(RelativePath, Format)`**,
      section-per-component, conflicting `(path, format, section)` fails fast.
- [ ] Any additional configuration format has an approved extension contract and complete lifecycle tests.
- [ ] Existing store-based consumers still build via the compat `NewtonsoftJson` path.
- [ ] TypeScript settings client still works against the new write path (see Level 6/10).