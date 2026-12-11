import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { HubConnection, HubConnectionBuilder } from '@microsoft/signalr';
import { HubService } from '../../src/services/hub.service';
import { SettingsStore } from '../../src/stores/settings.store';
import { HubPaths, LogHubMethods, SettingsHubMethods, type SchemaList } from '../../src/signalr/contract';

// Read-only checks against a running framework host. Set XPLERIA_HUB_URL to its base URL, for example
// http://localhost:5000/. Without it the suite is skipped.
const baseUrl = process.env.XPLERIA_HUB_URL;

function connect(path: string): HubConnection {
  return new HubConnectionBuilder().withUrl(new URL(path, baseUrl).toString()).build();
}

async function waitFor(predicate: () => boolean, timeoutMs = 5000): Promise<void> {
  const started = Date.now();
  while (!predicate()) {
    if (Date.now() - started > timeoutMs) {
      throw new Error('Timed out waiting for the server message.');
    }
    await new Promise((resolve) => setTimeout(resolve, 50));
  }
}

/** The client under test: HubService routing plus SettingsStore, as a consumer would wire them. */
class LiveSettingsClient extends HubService {
  public readonly store: SettingsStore;
  public updatedCount = 0;

  constructor(hubUrl: string, schemaList: SchemaList) {
    super('live-settings', hubUrl, [SettingsHubMethods.settingsUpdated, SettingsHubMethods.settingsChanged]);
    this.store = new SettingsStore(schemaList);
  }

  protected settingsUpdated(payload: unknown): void {
    this.updatedCount++;
    this.store.updateSettings(payload as { list: Record<string, unknown> });
  }

  protected settingsChanged(key: string, settings: unknown): void {
    this.store.applySettingsChanged(key, settings);
  }
}

describe.skipIf(!baseUrl)('framework hubs (live server)', () => {
  const settings = baseUrl ? connect(HubPaths.settings) : undefined;
  const log = baseUrl ? connect(HubPaths.log) : undefined;
  const notification = baseUrl ? connect(HubPaths.notification) : undefined;
  const settingsUpdated: unknown[][] = [];

  beforeAll(async () => {
    settings?.on(SettingsHubMethods.settingsUpdated, (...args: unknown[]) => settingsUpdated.push(args));
    await settings?.start();
    await log?.start();
    await notification?.start();
  });

  afterAll(async () => {
    await settings?.stop();
    await log?.stop();
    await notification?.stop();
  });

  it('settings hub sends SettingsUpdated with one argument on connect', async () => {
    await waitFor(() => settingsUpdated.length > 0);

    expect(settingsUpdated[0]).toHaveLength(1);
    expect(typeof settingsUpdated[0][0]).toBe('object');
  });

  it('settings hub GetSchemaList resolves to a map of JSON Schema text', async () => {
    const schemas = await settings?.invoke<Record<string, string>>(SettingsHubMethods.getSchemaList);

    expect(schemas).toBeDefined();
    for (const schema of Object.values(schemas ?? {})) {
      expect(typeof schema).toBe('string');
      expect(() => JSON.parse(schema)).not.toThrow();
    }
  });

  it('log hub accepts LogInformation with one string argument', async () => {
    // A void hub method resolves with null in the SignalR JS client.
    await expect(log?.invoke(LogHubMethods.information, 'live contract check')).resolves.toBeNull();
  });

  it('notification hub connects', () => {
    expect(notification?.state).toBe('Connected');
  });

  it('HubService routes the live SettingsUpdated into SettingsStore without errors', async () => {
    const schemaList = (await settings?.invoke<SchemaList>(SettingsHubMethods.getSchemaList)) ?? {};
    const client = new LiveSettingsClient(new URL(HubPaths.settings, baseUrl).toString(), schemaList);

    await waitFor(() => client.updatedCount > 0);

    expect(client.isConnected).toBe(true);
    // The server may legitimately have no user-editable settings ({ list: {} }), so compare with
    // what the snapshot listed rather than expecting entries.
    const listed = Object.keys((settingsUpdated[0]?.[0] as { list?: Record<string, unknown> } | undefined)?.list ?? {});
    expect([...client.store.settings.keys()].sort()).toEqual(listed.sort());
  });

  it('SettingsUpdated is a SettingsSnapshot: an object with a list, never null', async () => {
    expect(settingsUpdated.length).toBeGreaterThan(0);
    const [payload] = settingsUpdated[0] as [{ list?: Record<string, unknown> } | null];
    expect(payload).not.toBeNull();
    expect(typeof payload?.list).toBe('object');
    for (const value of Object.values(payload?.list ?? {})) {
      expect(value).not.toHaveProperty('schema');
    }
  });

  // Set XPLERIA_EXPECT_EXAMPLE_SETTINGS=1 only against the example app (examples/App), which loads
  // ExampleUserSettings with its defaults. Elsewhere this test is skipped.
  it.skipIf(process.env.XPLERIA_EXPECT_EXAMPLE_SETTINGS !== '1')('SettingsUpdated carries the example user settings at their defaults', async () => {
    await waitFor(() => settingsUpdated.length > 0);

    // The key is the settings type's full name (SettingsSnapshot.Create); the values are camelCase on the wire.
    const [payload] = settingsUpdated[0] as [{ list: Record<string, unknown> }];
    expect(payload.list['Xpleria.Example.Module.SelfHost.Settings.ExampleUserSettings']).toEqual({
      greeting: 'Hello from the example',
      refreshSeconds: 30,
    });
  });
});
