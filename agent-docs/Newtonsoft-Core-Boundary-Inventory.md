# Newtonsoft/core boundary inventory

**Scope:** implement the inventory action in owner decision 2. This is evidence and a recommendation, not an owner-ratified final package-boundary choice. The authority remains `Owner-Decisions-2026-10-19.md`.

**Baseline:** commit `1a9c85e` (`feat: implement component config schema discovery`), branch `feature/modernization`.

## Finding

The new `Xpleria.LightFrame.Configuration` subsystem can operate without Newtonsoft.Json. Its project has no reference to the core project and no Newtonsoft dependency; its lifecycle and one-time legacy-store migrator use `System.Text.Json` / `System.Text.Json.Nodes`. This is verified by its `.csproj`, package resolution, and the `LegacyConfigMigrator` implementation.

The *existing core package* cannot drop Newtonsoft.Json without moving or replacing legacy behavior. The dependency is both an implementation dependency and part of several public contracts. Core directly serializes/deserializes `ConfigStore` files from `BaseApplication`, while public legacy configuration types expose Newtonsoft APIs or attributes. Packages that depend on core inherit the dependency transitively.

## Dependency boundary observed

- `src/Xpleria.LightFrame.Configuration/Xpleria.LightFrame.Configuration.csproj` has no `ProjectReference` to core and no `Newtonsoft.Json` `PackageReference`. Its runtime dependencies include `JsonSchema.Net` 9.4.1 and Microsoft.Extensions configuration/options packages.
- `src/Xpleria.LightFrame/Xpleria.LightFrame.csproj` directly references `Newtonsoft.Json` and the new Configuration project. The packed core nuspec declares `Newtonsoft.Json` 13.0.3 as a dependency.
- The packed Configuration nuspec does not declare Newtonsoft.Json. The packed Web package references `Xpleria.LightFrame`; `dotnet list package` for Web confirms Newtonsoft.Json 13.0.3 is transitive through core.
- The current SignalR setup uses `AddJsonProtocol` and `System.Text.Json`; there is no current `Microsoft.AspNetCore.SignalR.Protocols.NewtonsoftJson` project reference. This web protocol is not the reason core still needs Newtonsoft.
- `LegacyConfigMigrator` reads the old store's `list` JSON shape with `JsonNode.Parse` and applies values through `ConfigLifecycleManager`. It does not use Newtonsoft at runtime. It is a format-compatible reader, not a dependency on the legacy serializer implementation.

## Legacy public surface and coupling

| Surface | Newtonsoft coupling | Boundary implication |
| --- | --- | --- |
| `JsonConfig` / `EmptyJsonConfig` | `JsonConfig` is a public abstract base class; it uses `JsonConvert` for serialization, population, and legacy store reads, and carries a Newtonsoft `[JsonIgnore]` attribute. Existing derived config types inherit it. | Moving it changes the assembly/package identity for consumers and requires moving the legacy base class and its behavior together. |
| `JsonConfigConverter` | Public subclass of `Newtonsoft.Json.JsonConverter`; its public overrides use `JsonReader` and `JsonSerializer`, and its implementation uses `JObject`/`JToken` plus reflection to rehydrate store values. | This is a direct public Newtonsoft type leak; it cannot remain in core while core drops the package. |
| `JsonSettings.SerializerSettings` | Public property returns `Newtonsoft.Json.JsonSerializerSettings`. | Direct public API dependency; replacing it is a source/binary contract change. |
| `OrderedCamelCasePropertyNamesContractResolver` | Public subclass of `CamelCasePropertyNamesContractResolver`; its protected override uses `IList<JsonProperty>`. | Public inheritance/extension surface also leaks Newtonsoft types. |
| `ConfigStore` | Public `IConfigStore` implementation; its `List` property has a Newtonsoft `[JsonProperty(ItemConverterType = ...)]` attribute naming `JsonConfigConverter`. | The store's wire format depends on the converter and serializer settings. |
| `ConstantsConfig` | Public properties use Newtonsoft `[JsonProperty]` attributes for legacy file names. | Private parser replacement is possible, but serializer compatibility must be retained if the old file format remains supported. |
| `ConstantsInitializer` | Its public return types do not expose Newtonsoft, but private loading/parsing uses `JObject`; `LoadFromFile` materializes `ConstantsConfig`. | Internal implementation could be migrated independently, but it is still an in-core dependency today. |
| `BaseApplication` | Public signatures do not expose Newtonsoft, but runtime code directly calls `JsonConvert.DeserializeObject<ConfigStore>` for both legacy stores and serializes the stores back to disk. | The dependency is part of the core host's runtime path, not only an unused compatibility API. |
| `UtcDateTimeConverter` | Uses `System.Text.Json.Serialization.JsonConverter<DateTime>`, not Newtonsoft. | Not part of the Newtonsoft extraction set. |

The Abstractions contracts `IConfigStore`, `IJsonConfig`, and `IElementConfig` use framework types and strings rather than Newtonsoft types. They nevertheless connect the old public store/config model to `BaseApplication`. The new one-parameter `IComponentConfig` API is separate from the legacy `IElementConfig` / `ComponentConfig<TDevConfig,TUserSettings>` pair.

## Recommendation (not an owner decision)

Do not create a thin `Xpleria.LightFrame.NewtonsoftJson` wrapper now. It would not remove the dependency from core while `BaseApplication` still owns the legacy store read/write path and the public legacy types remain in the core assembly. The new configuration package already has the clean, Newtonsoft-free boundary the modernization needs for new consumers.

Keep the dependency in core temporarily, consistent with the owner's **defer extraction** ruling. Before 1.0, choose explicitly between:

1. **Retain compatibility:** keep the legacy types and store behavior in core and accept Newtonsoft.Json as a core dependency; or
2. **Break and isolate:** move the legacy public types, converter/settings/resolver, constants handling, and store persistence integration together into `Xpleria.LightFrame.NewtonsoftJson` (or remove them as an explicitly approved breaking change), then verify core and its new configuration path no longer depend on Newtonsoft.

The inventory answers that the *new configuration subsystem* is independent. It does not decide which long-term compatibility policy the owner wants. The pre-1.0 boundary decision remains open; do not report recommendation 1 or 2 above as approved.

## Verification boundaries

- Verified by source: the only current `Newtonsoft.Json` `PackageReference` is in the core project; `Configuration` has none.
- Verified by package output: core nuspec declares Newtonsoft.Json 13.0.3; Web resolves it transitively via core; Configuration's nuspec has no Newtonsoft dependency.
- Verified by source: current SignalR setup uses the System.Text.Json protocol.
- Not established here: the full compatibility expectations of external consumers of the legacy public API, runtime trimming/AOT behavior, or a complete extraction/migration plan. Those remain part of the pre-1.0 decision, not evidence that a wrapper package is already viable.
