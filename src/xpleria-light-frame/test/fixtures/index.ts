/**
 * Fixtures of the SignalR wire contract. Each JSON file is the payload of one hub message, in the
 * System.Text.Json hub protocol shape (camelCase, string enums, nulls omitted, ISO-8601 dates).
 *
 * `*.stj-captured.json` files were recorded from a scratch ASP.NET host (net10.0, SignalR, the JSON
 * options of src/Xpleria.LightFrame.Web/DependencyInjection/DefaultWebConfiguration.cs) that mirrors the
 * hub classes. Settings type names there are `Xpleria.Probe.AppSettings`.
 *
 * `settings-updated.json` is the SettingsUpdated payload shape produced by
 * src/Xpleria.LightFrame.Web/SignalR/SettingsSnapshot.cs (not captured from a live repo build).
 */
import settingsUpdatedJson from './settings-updated.json';
import settingsChangedCaptured from './settings-changed.stj-captured.json';
import settingsChangedIntended from './settings-changed.intended.json';
import getSchemaListCaptured from './get-schema-list.stj-captured.json';

/**
 * `SettingsUpdated` (one argument), sent by `SettingsHub.OnConnectedAsync`.
 * C# type: `SettingsSnapshot` (src/Xpleria.LightFrame.Web/SignalR/SettingsSnapshot.cs),
 * `record SettingsSnapshot(IReadOnlyDictionary<string, JsonNode?> List)`, serialized as `{ "list": { key: settings } }`.
 * Each entry is the settings object of its runtime type (`AppSettings : JsonConfig`, src/Xpleria.LightFrame/Config/JsonConfig.cs)
 * with the `schema` member removed. `nickname` is null on the C# side and therefore omitted (`WhenWritingNull`).
 */
export const settingsUpdatedPayload = settingsUpdatedJson;

/**
 * `SettingsChanged` arguments as captured: `[fullyQualifiedName, settings]`.
 * C# source: `SettingsChangeBroadcaster.ClientMethod` (src/Xpleria.LightFrame.Web/SignalR/SettingsChangeBroadcaster.cs),
 * `SendAsync(ClientMethod, key, settings)` where `settings` is the concrete `TSettings`.
 * Includes an extra `schema` property (the inherited `JsonConfig.Schema`, only `[JsonIgnore]`d for Newtonsoft).
 */
export const settingsChangedFromServer = settingsChangedCaptured as [string, Record<string, unknown>];

/**
 * `SettingsChanged` arguments in the intended shape (without the extra `schema` property).
 * C# type: `TSettings` = `AppSettings : JsonConfig` (src/Xpleria.LightFrame/Config/JsonConfig.cs).
 */
export const settingsChangedIntendedArgs = settingsChangedIntended as [string, Record<string, unknown>];

/**
 * `GetSchemaList()` result, captured. C# type: `IDictionary<string, string>`
 * (`SettingsHub.GetSchemaList`, src/Xpleria.LightFrame.Web/SignalR/Hubs/SettingsHub.cs). Values are JSON Schema text.
 */
export const getSchemaListFromServer = getSchemaListCaptured as Record<string, string>;
