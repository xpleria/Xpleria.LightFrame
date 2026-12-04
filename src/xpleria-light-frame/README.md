# @xpleria/light-frame

TypeScript SignalR client for the hubs of the Xpleria.LightFrame framework.

## Install

```sh
npm install @xpleria/light-frame @microsoft/signalr rxjs
```

Peer dependencies: `@microsoft/signalr` `>=8 <12` (verified with 8.0.29, 9.0.19, 10.0.11 and 11.0.0:
typecheck, unit tests, and the live suite) and `rxjs` `^7.8`.

The build output is ESM with extensionless relative imports, so consume it through a bundler
(Angular, Vite, webpack). Plain Node ESM cannot load it directly.

From this repository:

```sh
npm ci
npm run build      # cleans dist/, compiles src/, writes the publishable dist/package.json
npm test           # unit tests (mocked HubConnection, no server needed)
npm run typecheck  # src, tests and ../xpleria-utils
```

Publish the build output with `npm publish ./dist`. The root `package.json` `main`/`types`/`exports`
point at `dist/` for in-repo consumers.

## Hubs

Paths are relative to the application base href. They are mapped in
`src/Xpleria.LightFrame.Web/Extensions/EndpointExtensions.cs` (`AddFrameworkHubs`).

| Hub | Path | Server to client | Client to server |
|---|---|---|---|
| `LogHub` | `framework/log-hub` | none | `LogCritical`, `LogDebug`, `LogError`, `LogInformation`, `LogTrace`, `LogWarning` (each `(message: string)`) |
| `NotificationHub` | `framework/notification-hub` | none | none |
| `SettingsHub` | `framework/settings-hub` | `SettingsUpdated(snapshot)` on connect; `SettingsChanged(name, settings)` on every change | `GetSchemaList()`, `UpdateSettings(name: string, settingsJson: string)` |

The constants are exported as `HubPaths`, `LogHubMethods`, and `SettingsHubMethods`.

The client never sends subscription messages. No framework hub implements them.

## Payload contract

Derived from the System.Text.Json hub protocol configured in
`src/Xpleria.LightFrame.Web/DependencyInjection/DefaultWebConfiguration.cs`:

- Property names are camelCase.
- Enums are strings, for example `"Metric"`, never numbers.
- Null properties are omitted. Treat a missing property as "use the schema default".
- Dates are ISO-8601 strings (`"2026-12-04T10:00:00Z"`). The client does not parse them.
- Payloads may carry extra properties. Ignore unknown properties.
- Arguments are positional, in the order listed above. A `CancellationToken` parameter is not sent.
- `UpdateSettings` takes the settings as a JSON **string** as its second argument. Passing an object
  fails with `InvalidDataException: Error binding arguments`. Build the arguments with
  `toUpdateSettingsArgs(name, settings)`.
- `GetSchemaList` returns a map of settings type name to JSON Schema text. Parse each value with `JSON.parse`.

## Usage

```ts
import { HubService, HubPaths, SettingsHubMethods, SettingsStore } from '@xpleria/light-frame';

class SettingsClient extends HubService {
  constructor(private readonly store: SettingsStore, baseHref: string) {
    super('settings', new URL(HubPaths.settings, baseHref).toString(),
      [SettingsHubMethods.settingsUpdated, SettingsHubMethods.settingsChanged]);
  }

  protected settingsUpdated(payload: unknown): void {
    this.store.updateSettings(payload as { list: Record<string, unknown> });
  }

  protected settingsChanged(name: string, settings: unknown): void {
    this.store.applySettingsChanged(name, settings);
  }
}
```

Server methods are routed by name: `SettingsUpdated` calls `settingsUpdated`, with the first letter
lower-cased. A hub method without a matching protected method is logged as an error.

## Known server issues

These are defects on the .NET side. The client cannot work around them. They were confirmed against
a live hub (SignalR 11 JS client, System.Text.Json hub protocol, ASP.NET Core net10.0).

1. **Fixed: `SettingsUpdated` dropped the settings values.** It used to carry only `{ "schema": "..." }`
   per entry, because System.Text.Json serialized `IJsonConfig` by its interface members. The server now
   sends `SettingsSnapshot` (`src/Xpleria.LightFrame.Web/SignalR/SettingsSnapshot.cs`): each entry is the
   camelCase settings object of its runtime type, `schema` removed, and `list` is never null. Covered by
   `SettingsUpdated carries the settings values and no schema member` in `test/signalr-contract.test.ts`.
   The fixture follows the C# shape; it was not captured from a live repo build (see the note in
   `test/fixtures/index.ts`).
2. *Withdrawn (2026-12-04).* An earlier note said `schema` leaks into `SettingsChanged`. That came from a
   stand-in probe server that broadcast a legacy `JsonConfig`. The real `SettingsChangeBroadcaster` only
   broadcasts component-config settings types (plain options classes from `IOptionsMonitor<T>`), which have
   no `schema` member.
3. *Withdrawn (2026-12-04).* The `AddFrameworkHubs` XML doc path `/[base-href]/framework/[hub-name]-hub` is
   correct: the mapped paths are prefixed with the base href (`GetAbsolutePath(baseHref)`).

## Changes in 0.1.0

- Removed `HubService.subscribe`/`unsubscribe` and the `autoSubscribeDefault` constructor parameter. They sent
  `Subscribe`/`Unsubscribe`, which no hub implements, and returned unhandled rejections.
  The constructor is now `(serviceName, hubUrl, hubMethods?, autoInitiateConnection?, autoReconnect?)`.
- Added `SettingsStore.onSettingsChanged` / `applySettingsChanged` for `SettingsChanged`.
- Added `HubService.invoke` (protected) for client-to-server calls.
- Added the `index.ts` barrel, `HubPaths`, `LogHubMethods`, `SettingsHubMethods`, `toUpdateSettingsArgs`.
- Peer dependency `@microsoft/signalr` widened from `^7` to `>=8 <12`. `rxjs` stays on `^7`.
- Build uses a cross-platform Node script (`scripts/build.mjs`) instead of `xcopy`.

## Tests

- `npm test`: unit tests against a mocked `HubConnection`. They assert method names, argument counts and
  order, payload routing, and the contract fixtures in `test/fixtures` (each fixture cites its C# type).
- `XPLERIA_HUB_URL=http://host:port/ npm run test:integration`: runs read-only checks against a live
  server (connect, `SettingsUpdated`, `GetSchemaList`, `LogInformation`). Skipped when the variable is unset.
