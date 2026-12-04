import { beforeEach, describe, expect, it, vi } from 'vitest';
import { HubConnectionState } from '@microsoft/signalr';
import { HubService } from '../src/services/hub.service';
import { SettingsStore } from '../src/stores/settings.store';
import {
  HubPaths,
  LogHubMethods,
  SettingsHubMethods,
  toUpdateSettingsArgs,
  type SchemaList,
} from '../src/signalr/contract';
import {
  getSchemaListFromServer,
  settingsChangedFromServer,
  settingsChangedIntendedArgs,
  settingsUpdatedPayload,
} from './fixtures';

// A minimal stand-in for HubConnection: records start/invoke calls and lets a test push server messages.
const mock = vi.hoisted(() => {
  const connections: FakeHubConnection[] = [];

  class FakeHubConnection {
    public state: string = 'Disconnected';
    public started = 0;
    public readonly invocations: Array<{ method: string; args: unknown[] }> = [];
    public readonly invokeResults = new Map<string, unknown>();
    private readonly handlers = new Map<string, Array<(...args: unknown[]) => void>>();

    constructor(public readonly url: string) {}

    public onclose(_callback: (err?: Error) => void): void {
      // Not exercised: the connection never closes in these tests.
    }

    public on(method: string, handler: (...args: unknown[]) => void): void {
      const list = this.handlers.get(method) ?? [];
      list.push(handler);
      this.handlers.set(method, list);
    }

    public async start(): Promise<void> {
      this.started++;
      this.state = 'Connected';
    }

    public async stop(): Promise<void> {
      this.state = 'Disconnected';
    }

    public async invoke(method: string, ...args: unknown[]): Promise<unknown> {
      this.invocations.push({ method, args });
      return this.invokeResults.get(method);
    }

    /** Simulates a server-to-client message. */
    public emit(method: string, ...args: unknown[]): void {
      for (const handler of this.handlers.get(method) ?? []) {
        handler(...args);
      }
    }

    public sent(): string[] {
      return this.invocations.map((invocation) => invocation.method);
    }
  }

  class FakeHubConnectionBuilder {
    private url = '';

    public withUrl(url: string): this {
      this.url = url;
      return this;
    }

    public configureLogging(): this {
      return this;
    }

    public build(): FakeHubConnection {
      const connection = new FakeHubConnection(this.url);
      connections.push(connection);
      return connection;
    }
  }

  return { connections, FakeHubConnectionBuilder };
});

vi.mock('@microsoft/signalr', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@microsoft/signalr')>();
  return { ...actual, HubConnectionBuilder: mock.FakeHubConnectionBuilder };
});

const BASE = 'https://app.test/';

/** Lets the HubService's deferred init (setTimeout 0) and the connection start run. */
async function flush(): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve, 0));
  await new Promise((resolve) => setTimeout(resolve, 0));
}

/** Settings client: routes the two server messages of SettingsHub to a SettingsStore. */
class SettingsClient extends HubService {
  public readonly calls: Array<{ method: string; args: unknown[] }> = [];

  constructor(private readonly store: SettingsStore, hubUrl: string) {
    super('settings', hubUrl, [SettingsHubMethods.settingsUpdated, SettingsHubMethods.settingsChanged]);
  }

  protected settingsUpdated(payload: unknown): void {
    this.calls.push({ method: SettingsHubMethods.settingsUpdated, args: [payload] });
    this.store.updateSettings(payload as { list: Record<string, unknown> });
  }

  protected settingsChanged(...args: unknown[]): void {
    this.calls.push({ method: SettingsHubMethods.settingsChanged, args });
    const [key, value] = args as [string, unknown];
    this.store.applySettingsChanged(key, value);
  }

  public getSchemaList(): Promise<SchemaList> {
    return this.invoke<SchemaList>(SettingsHubMethods.getSchemaList);
  }

  public updateSettings(fullyQualifiedName: string, settings: unknown): Promise<void> {
    return this.invoke<void>(SettingsHubMethods.updateSettings, ...toUpdateSettingsArgs(fullyQualifiedName, settings));
  }
}

class LogClient extends HubService {
  constructor(hubUrl: string) {
    super('log', hubUrl);
  }

  public information(message: string): Promise<void> {
    return this.invoke<void>(LogHubMethods.information, message);
  }
}

const SETTINGS_TYPE = 'Xpleria.Probe.AppSettings, Xpleria.Probe';

async function connectSettingsClient(schemaList: SchemaList = getSchemaListFromServer) {
  const store = new SettingsStore(schemaList);
  const client = new SettingsClient(store, BASE + HubPaths.settings);
  await flush();
  const connection = mock.connections[mock.connections.length - 1];
  return { store, client, connection };
}

beforeEach(() => {
  mock.connections.length = 0;
});

describe('hub endpoints', () => {
  it('uses the paths that EndpointExtensions.AddFrameworkHubs maps', () => {
    expect(HubPaths).toEqual({
      log: 'framework/log-hub',
      notification: 'framework/notification-hub',
      settings: 'framework/settings-hub',
    });
  });

  it('connects to the settings hub URL and starts the connection', async () => {
    const { client, connection } = await connectSettingsClient();

    expect(connection.url).toBe(`${BASE}framework/settings-hub`);
    expect(connection.started).toBe(1);
    expect(client.isConnected).toBe(true);
    expect(client.connectionState).toBe(HubConnectionState.Connected);
  });
});

describe('server-to-client messages', () => {
  it('SettingsUpdated arrives as a single argument: the settings store payload', async () => {
    const { client, connection } = await connectSettingsClient();

    connection.emit(SettingsHubMethods.settingsUpdated, settingsUpdatedPayload);

    expect(client.calls).toHaveLength(1);
    expect(client.calls[0].method).toBe('SettingsUpdated');
    expect(client.calls[0].args).toHaveLength(1);
    expect(client.calls[0].args[0]).toEqual(settingsUpdatedPayload);
  });

  it('SettingsUpdated fills the settings and the form values', async () => {
    const { store, connection } = await connectSettingsClient(getSchemaListFromServer);
    // Snapshot keys are the same keys GetSchemaList uses.
    connection.emit(SettingsHubMethods.settingsUpdated, settingsUpdatedPayload);

    expect(store.settings.get(SETTINGS_TYPE)).toEqual(settingsUpdatedPayload.list?.[SETTINGS_TYPE]);
    const schema = store.schemaMap.get(SETTINGS_TYPE);
    expect(schema?.properties.theme.value).toBe('dark');
    expect(schema?.properties.units.value).toBe('Metric');
    expect(schema?.properties.refreshIntervalSeconds.value).toBe(30);
    expect(schema?.properties.windowPosition.properties.x.value).toBe(10);
  });

  it('a property omitted by the server (C# null, WhenWritingNull) falls back to the schema default', async () => {
    const { store, connection } = await connectSettingsClient();

    connection.emit(SettingsHubMethods.settingsUpdated, settingsUpdatedPayload);

    // `nickname` is null on the C# side and therefore absent from the payload.
    expect(settingsUpdatedPayload.list?.[SETTINGS_TYPE]).not.toHaveProperty('nickname');
    expect(store.schemaMap.get(SETTINGS_TYPE)?.properties.nickname.value).toBe('guest');
  });

  it('SettingsUpdated carries the settings values and no schema member', async () => {
    const { store, connection } = await connectSettingsClient();

    connection.emit(SettingsHubMethods.settingsUpdated, settingsUpdatedPayload);

    const value = store.settings.get(SETTINGS_TYPE) as Record<string, unknown>;
    expect(value).toMatchObject({ theme: 'dark', refreshIntervalSeconds: 30, units: 'Metric' });
    expect(value).not.toHaveProperty('schema');
  });

  it('an empty SettingsUpdated snapshot ({ list: {} }) is accepted and leaves no values', async () => {
    const { store, connection } = await connectSettingsClient();

    expect(() => connection.emit(SettingsHubMethods.settingsUpdated, { list: {} })).not.toThrow();
    expect(store.settings.size).toBe(0);
  });

  it('SettingsChanged arrives as two arguments: fully qualified name and settings object', async () => {
    const { client, connection } = await connectSettingsClient();

    connection.emit(SettingsHubMethods.settingsChanged, ...settingsChangedIntendedArgs);

    expect(client.calls).toHaveLength(1);
    const [key, value] = client.calls[0].args;
    expect(client.calls[0].args).toHaveLength(2);
    expect(typeof key).toBe('string');
    expect(typeof value).toBe('object');
  });

  it('SettingsChanged updates the store and raises onSettingsChanged', async () => {
    const { store, connection } = await connectSettingsClient();
    const changed = vi.fn();
    store.onSettingsChanged(changed);

    connection.emit(SettingsHubMethods.settingsChanged, ...settingsChangedIntendedArgs);

    expect(changed).toHaveBeenCalledWith({ key: SETTINGS_TYPE, value: settingsChangedIntendedArgs[1] });
    expect(store.settings.get(SETTINGS_TYPE)).toEqual(settingsChangedIntendedArgs[1]);
  });

  it('SettingsChanged carries an extra schema property that consumers can ignore', async () => {
    const { store, connection } = await connectSettingsClient();

    connection.emit(SettingsHubMethods.settingsChanged, ...settingsChangedFromServer);

    const value = store.settings.get(SETTINGS_TYPE) as Record<string, unknown>;
    expect(value.theme).toBe('dark');
    expect(typeof value.schema).toBe('string');
  });

  it('enums are strings and dates are ISO-8601 strings on the wire', () => {
    const value = settingsChangedFromServer[1];

    expect(value.units).toBe('Metric');
    expect(value.lastChangedUtc).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?Z$/);
  });
});

describe('client-to-server calls', () => {
  it('never sends Subscribe or Unsubscribe (no framework hub implements them)', async () => {
    const { client, connection } = await connectSettingsClient();

    client.updateSettings(SETTINGS_TYPE, { theme: 'light' });
    await flush();

    expect(connection.sent()).not.toContain('Subscribe');
    expect(connection.sent()).not.toContain('Unsubscribe');
    expect('subscribe' in client).toBe(false);
  });

  it('GetSchemaList takes no arguments and resolves to the schema list', async () => {
    const { client, connection } = await connectSettingsClient();
    connection.invokeResults.set(SettingsHubMethods.getSchemaList, getSchemaListFromServer);

    const result = await client.getSchemaList();

    expect(connection.invocations.slice(-1)[0]).toEqual({ method: 'GetSchemaList', args: [] });
    expect(result).toEqual(getSchemaListFromServer);
    const schema = JSON.parse(result[SETTINGS_TYPE]) as { properties: Record<string, { title: string }> };
    expect(schema.properties.theme.title).toBe('Theme');
  });

  it('UpdateSettings sends the type name and the settings as a JSON string', async () => {
    const { client, connection } = await connectSettingsClient();

    await client.updateSettings(SETTINGS_TYPE, { theme: 'light', windowPosition: { x: 1, y: 2 } });

    const last = connection.invocations.slice(-1)[0];
    expect(last?.method).toBe('UpdateSettings');
    expect(last?.args).toHaveLength(2);
    expect(typeof last?.args[1]).toBe('string');
    expect(JSON.parse(last?.args[1] as string)).toEqual({ theme: 'light', windowPosition: { x: 1, y: 2 } });
  });

  it('LogInformation takes one string argument (the message)', async () => {
    const connections = mock.connections.length;
    const client = new LogClient(BASE + HubPaths.log);
    await flush();
    const connection = mock.connections[connections];

    await client.information('hello');

    expect(connection.url).toBe(`${BASE}framework/log-hub`);
    expect(connection.invocations.slice(-1)[0]).toEqual({ method: 'LogInformation', args: ['hello'] });
  });
});

describe('contract constants', () => {
  it('LogHub method names match LogHub.cs', () => {
    expect(Object.values(LogHubMethods).sort()).toEqual([
      'LogCritical',
      'LogDebug',
      'LogError',
      'LogInformation',
      'LogTrace',
      'LogWarning',
    ]);
  });

  it('SettingsHub method names match SettingsHub.cs and SettingsChangeBroadcaster.cs', () => {
    expect(SettingsHubMethods).toEqual({
      settingsUpdated: 'SettingsUpdated',
      settingsChanged: 'SettingsChanged',
      getSchemaList: 'GetSchemaList',
      updateSettings: 'UpdateSettings',
    });
  });

  it('toUpdateSettingsArgs produces two strings, the second being parseable JSON', () => {
    const [name, json] = toUpdateSettingsArgs('A.B, C', { a: 1 });

    expect(name).toBe('A.B, C');
    expect(json).toBe('{"a":1}');
  });
});
