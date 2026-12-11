/**
 * Wire contract of the Xpleria.LightFrame framework hubs.
 *
 * Derived from the .NET side (src/Xpleria.LightFrame.Web): the hubs are mapped in
 * Extensions/EndpointExtensions.cs, the payloads are serialized by the System.Text.Json hub protocol
 * configured in DependencyInjection/DefaultWebConfiguration.cs. That protocol writes camelCase
 * property names, enums as strings, omits null properties and writes dates as ISO-8601 strings.
 */

/** Hub endpoint paths, relative to the application base href. */
export const HubPaths = {
  /** SignalR hub `LogHub` (src/Xpleria.LightFrame.Web/SignalR/Hubs/LogHub.cs). */
  log: 'framework/log-hub',
  /** SignalR hub `NotificationHub` (src/Xpleria.LightFrame.Web/SignalR/Hubs/NotificationHub.cs). No methods. */
  notification: 'framework/notification-hub',
  /** SignalR hub `SettingsHub` (src/Xpleria.LightFrame.Web/SignalR/Hubs/SettingsHub.cs). */
  settings: 'framework/settings-hub',
} as const;

/**
 * Client-to-server methods of `LogHub`. Each takes one `string` argument: the message.
 */
export const LogHubMethods = {
  critical: 'LogCritical',
  debug: 'LogDebug',
  error: 'LogError',
  information: 'LogInformation',
  trace: 'LogTrace',
  warning: 'LogWarning',
} as const;

/**
 * Methods of `SettingsHub`, both directions.
 */
export const SettingsHubMethods = {
  /**
   * Server-to-client, sent once to the caller on connect. One argument: the settings store
   * (`ConfigStore`, see {@link SettingsStorePayload}).
   */
  settingsUpdated: 'SettingsUpdated',
  /**
   * Server-to-client, broadcast to all clients when a settings file changes.
   * Two arguments: the fully qualified settings type name (string), and the new settings object
   * (see {@link SettingsChangedPayload}).
   */
  settingsChanged: 'SettingsChanged',
  /**
   * Client-to-server, no arguments. Resolves to a {@link SchemaList}.
   */
  getSchemaList: 'GetSchemaList',
  /**
   * Client-to-server. Two `string` arguments: the fully qualified settings type name and the settings
   * as a JSON document. The second argument must be a JSON string, not an object: use
   * {@link toUpdateSettingsArgs}.
   */
  updateSettings: 'UpdateSettings',
} as const;

/**
 * Result of `GetSchemaList`: the key is the settings type name, the value is the JSON Schema
 * document as text (parse it with `JSON.parse`).
 */
export type SchemaList = Record<string, string>;

/**
 * The `SettingsUpdated` payload: the `SettingsSnapshot` record
 * (src/Xpleria.LightFrame.Web/SignalR/SettingsSnapshot.cs), serialized as `{ "list": { key: settings } }`.
 *
 * - `list` is never null. An empty object means no user-editable settings.
 * - Keys are the settings type names that `GetSchemaList`, `UpdateSettings` and `SettingsChanged` use.
 *   Legacy store entries use their assembly-qualified name, component configs their full name.
 * - Each value is the camelCase settings object of its runtime type. The `schema` member is removed.
 * - A component config wins over a legacy entry with the same key.
 */
export interface SettingsStorePayload {
  list?: Record<string, Record<string, unknown>>;
}

/**
 * The `SettingsChanged` settings argument: a camelCase object of the concrete settings type.
 * Extra properties (such as `schema`) are present and must be ignored by consumers.
 */
export type SettingsChangedPayload = Record<string, unknown>;

/**
 * Builds the arguments of `UpdateSettings`: the settings type name and the settings as JSON text.
 * @param fullyQualifiedName The settings type name (the key used in the schema list).
 * @param settings The settings object, serialized with `JSON.stringify`.
 */
export function toUpdateSettingsArgs(fullyQualifiedName: string, settings: unknown): [string, string] {
  return [fullyQualifiedName, JSON.stringify(settings)];
}
