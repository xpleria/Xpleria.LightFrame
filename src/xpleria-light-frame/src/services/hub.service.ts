import { LogLevel, HubConnectionState, IHttpConnectionOptions } from '@microsoft/signalr';
import { Hub } from '../signalr/hub';
import { BaseService } from './base.service';
import { EventEmitter } from '../core/event-emitter';
import { Subscription } from 'rxjs';

export class HubService extends BaseService {
  private hubIsInitializedInternal = false;

  protected connectionInitiated = false;
  protected connected = new EventEmitter<void>();
  protected disconnected = new EventEmitter<void>();
  protected hub?: Hub;
  protected prototype: unknown;
  protected subscribedIds = new Array<string>();
  protected httpConnectionOptions?: IHttpConnectionOptions;

  protected get hubIsInitialized(): boolean {
    return this.hubIsInitializedInternal;
  }

  protected get hubMethods(): Array<string> {
    return this.hubMethodsInternal;
  }

  constructor(serviceName: string, private hubUrl: string, private hubMethodsInternal = new Array<string>(),
    autoSubscribeDefault = false, protected autoInitiateConnection = true, autoReconnect = true) {
    super(serviceName);

    // Execute outside the constructor
    setTimeout(() => this.init(autoReconnect, autoSubscribeDefault), 0);
  }

  private init(autoReconnect: boolean, autoSubscribeDefault: boolean) {
    this.hub = new Hub(this.hubUrl, this.httpConnectionOptions, LogLevel.Information, autoReconnect);
    this.hub.disconnected.subscribe(() => {
      this.subscribedIds = new Array<string>();
      this.disconnected.next();
    });

    this.hub.connected.subscribe(() => {
      this.connected.next();
    });

    for (const hubMethod of this.hubMethodsInternal) {
      this.subscribeHubMethod(hubMethod);
    }

    if (autoSubscribeDefault) {
      this.hub.connected.subscribe(() => {
        this.subscribe();
      });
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
   * Subscribes to the given ID.
   * @param subscriptionId The ID to subscribe to. Default: ''
   */
  protected subscribe(subscriptionId = ''): void {
    if (this.hub?.isConnected === false) {
      console.error(`${this.SERVICE_NAME} Service: Cannot subscribe when the Hub is not connected.`);
      return;
    }

    if (this.subscribedIds.includes(subscriptionId)) {
      console.error(`${this.SERVICE_NAME} Service: Already subscribed to ${subscriptionId}.`);
      return;
    }

    this.hub?.sendMessage('Subscribe', subscriptionId);
    this.subscribedIds.push(subscriptionId);
  }

  /**
   * Unsubscribes from the given ID.
   * @param subscriptionId The ID to unsubscribe from. Default: ''
   */
  protected unsubscribe(subscriptionId = ''): void {
    if (this.hub?.isConnected === false) {
      console.error(`${this.SERVICE_NAME} Service: Cannot unsubscribe when the Hub is not connected.`);
      return;
    }

    // Unsubscribe regardless of whether the ID is present in the subscribed list.
    // It is possible to send subscribe to hub directly.
    this.hub?.sendMessage('Unsubscribe', subscriptionId);
    if (this.subscribedIds.includes(subscriptionId)) {
      this.subscribedIds.splice(this.subscribedIds.indexOf(subscriptionId), 1);
    }
  }

  private subscribeHubMethod(hubMethod: string): void {
    if (!this.hub) {
      throw new Error(`${this.name} Hub not connected`);
    }

    const methodName = hubMethod.charAt(0).toLowerCase() + hubMethod.slice(1) as keyof typeof HubService;
    if (this[methodName] !== undefined && this[methodName] instanceof Function) {
      const method = this[methodName] as (...args: unknown[]) => void;
      this.hub?.on(hubMethod, (...args) => {
        method.apply(this, args);
      });
    } else {
      console.error(`${this.SERVICE_NAME} Service: Hub method '${methodName}' does not exist in '${this.constructor.name}'`);
    }
  }
}
