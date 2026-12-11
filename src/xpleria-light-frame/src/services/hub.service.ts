import { LogLevel, HubConnectionState, IHttpConnectionOptions } from '@microsoft/signalr';
import { Hub } from '../signalr/hub';
import { BaseService } from './base.service';
import { EventEmitter } from '../core/event-emitter';
import { Subscription } from 'rxjs';

/**
 * A service bound to one SignalR hub.
 *
 * Server-to-client methods listed in `hubMethods` are routed to a method of the
 * subclass whose name is the hub method name with a lower-case first letter
 * (`SettingsUpdated` -> `settingsUpdated`). The client sends no subscription
 * messages: none of the framework hubs implement one.
 */
export class HubService extends BaseService {
  private hubIsInitializedInternal = false;

  protected connectionInitiated = false;
  protected connected = new EventEmitter<void>();
  protected disconnected = new EventEmitter<void>();
  protected hub?: Hub;
  protected httpConnectionOptions?: IHttpConnectionOptions;

  protected get hubIsInitialized(): boolean {
    return this.hubIsInitializedInternal;
  }

  protected get hubMethods(): Array<string> {
    return this.hubMethodsInternal;
  }

  constructor(serviceName: string, private hubUrl: string, private hubMethodsInternal = new Array<string>(),
    protected autoInitiateConnection = true, autoReconnect = true) {
    super(serviceName);

    // Execute outside the constructor
    setTimeout(() => this.init(autoReconnect), 0);
  }

  private init(autoReconnect: boolean) {
    this.hub = new Hub(this.hubUrl, this.httpConnectionOptions, LogLevel.Information, autoReconnect);
    this.hub.disconnected.subscribe(() => {
      this.disconnected.next();
    });

    this.hub.connected.subscribe(() => {
      this.connected.next();
    });

    for (const hubMethod of this.hubMethodsInternal) {
      this.subscribeHubMethod(hubMethod);
    }

    if (this.autoInitiateConnection) {
      this.initiateConnection();
    }

    this.hubIsInitializedInternal = true;

    this.onInit();
  }

  public get isConnecting(): boolean {
    return this.hub ? this.hub.attemptingConnection : false;
  }

  public get connectionState(): HubConnectionState {
    return this.hub ? this.hub.state : HubConnectionState.Disconnected;
  }

  public get hasBeenConnected(): boolean {
    return this.hub ? this.hub.hasBeenConnected : false;
  }

  public get isConnected(): boolean {
    return this.hub?.state === HubConnectionState.Connected;
  }

  public get url(): string {
    return this.hubUrl;
  }

  public onConnected(callback: () => void): Subscription {
    return this.connected.subscribe(callback);
  }

  public onDisconnected(callback: () => void): Subscription {
    return this.disconnected.subscribe(callback);
  }

  public retryConnection(): void {
    if (!this.hub?.isConnected) {
      this.hub?.retryConnection();
    }
  }

  protected onInit(): void {
    console.log(`'${this.name}' hub initialized.`);
  }

  protected registerHubMethod(hubMethod: string) {
    if (this.hubMethodsInternal.includes(hubMethod)) {
      console.error(`${this.SERVICE_NAME} Service: Hub method '${hubMethod}' already subscribed!`);
      return;
    }

    this.hubMethodsInternal.push(hubMethod);

    if (this.hubIsInitializedInternal) {
      this.subscribeHubMethod(hubMethod);
    }
  }

  protected initiateConnection(): void {
    if (this.connectionInitiated) {
      return;
    }

    if (!this.hub) {
      this.autoInitiateConnection = true;
      return;
    }

    this.hub.connect();
    this.connectionInitiated = true;
  }

  /**
   * Invokes a hub method (client-to-server call) and resolves with its result.
   * Rejects when the hub is not connected or the server reports an error.
   * @param methodName The hub method name, case-sensitive (e.g. `GetSchemaList`).
   * @param args The arguments, in the order of the server method's parameters.
   */
  protected invoke<T = unknown>(methodName: string, ...args: unknown[]): Promise<T> {
    if (!this.hub) {
      return Promise.reject(new Error(`${this.SERVICE_NAME} Service: Hub is not initialized.`));
    }

    return this.hub.sendMessage<T>(methodName, ...args);
  }

  private subscribeHubMethod(hubMethod: string): void {
    if (!this.hub) {
      throw new Error(`${this.name} Hub not connected`);
    }

    const methodName = hubMethod.charAt(0).toLowerCase() + hubMethod.slice(1);
    const candidate = (this as unknown as Record<string, unknown>)[methodName];
    if (candidate instanceof Function) {
      const method = candidate as (...args: unknown[]) => void;
      this.hub?.on(hubMethod, (...args) => {
        method.apply(this, args);
      });
    } else {
      console.error(`${this.SERVICE_NAME} Service: Hub method '${methodName}' does not exist in '${this.constructor.name}'`);
    }
  }
}
