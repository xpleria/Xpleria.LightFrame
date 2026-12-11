/* eslint-disable no-magic-numbers */
import { HubConnection, HubConnectionState, HubConnectionBuilder, IHttpConnectionOptions, LogLevel } from '@microsoft/signalr';
import { Subscription } from 'rxjs';
import { EventEmitter } from '../core/event-emitter';

export class Hub {
  protected autoReconnectInternal: boolean;
  protected connection: HubConnection;
  protected hasBeenConnectedInternal = false;
  protected initialInterval = 1000;
  protected maxInterval = 60000;
  protected promise: Promise<void>;
  protected resolve!: (value?: void | PromiseLike<void>) => void;
  protected retries = 1;
  protected handshakeErrorCount = 0;
  protected handshakeError = new EventEmitter<void>();

  public isConnected = false;
  public attemptingConnection = false;
  public connected: EventEmitter<void> = new EventEmitter();
  public disconnected: EventEmitter<void> = new EventEmitter();
  public tryConnectTimeout?: ReturnType<typeof setTimeout>;

  public get autoReconnect(): boolean {
    return this.autoReconnectInternal;
  }

  public get hasBeenConnected(): boolean {
    return this.hasBeenConnectedInternal;
  }

  public get state(): HubConnectionState {
    return this.connection.state;
  }

  constructor(protected url: string, httpConnectionOptions?: IHttpConnectionOptions, logLevel = LogLevel.Information, autoReconnect = true) {
    this.autoReconnectInternal = autoReconnect;
    this.promise = new Promise<void>((resolve) => {
      this.resolve = resolve;
    });

    if (httpConnectionOptions) {
      this.connection = new HubConnectionBuilder()
        .withUrl(url, httpConnectionOptions)
        .configureLogging(logLevel)
        .build();
    } else {
      this.connection = new HubConnectionBuilder()
        .withUrl(url)
        .configureLogging(logLevel)
        .build();
    }

    this.connection.onclose((err) => {
      if (err) {
        console.error(err.toString());
      }
      this.isConnected = false;
      this.disconnected.next();
      if (this.autoReconnectInternal) {
        this.tryConnectTimeout = setTimeout(this.tryConnect.bind(this), this.initialInterval);
      }
    });
  }

  public connect(): void {
    if (this.attemptingConnection || this.isConnected) {
      return;
    }

    this.tryConnect();
  }

  public disableAutoReconnect(): void {
    this.autoReconnectInternal = false;
  }

  public enableAutoReconnect(): void {
    this.autoReconnectInternal = true;
  }

  public async sendMessage<T = unknown>(methodName: string, ...args: unknown[]): Promise<T> {
    await this.promise;
    return this.connection.invoke(methodName, ...args);
  }

  public on(methodName: string, newMethod: (...args: unknown[]) => void): void {
    this.connection.on(methodName, newMethod);
  }

  public onHandshakeError(callback: () => void): Subscription {
    return this.handshakeError.subscribe(callback);
  }

  public retryConnection(): void {
    if (this.tryConnectTimeout) {
      this.retries = 1;
      clearTimeout(this.tryConnectTimeout);
      this.tryConnect();
    }
  }

  private tryConnect(): void {
    if (this.attemptingConnection) {
      return;
    }

    this.attemptingConnection = true;
    this.connection.start().then(() => {
      this.attemptingConnection = false;
      this.hasBeenConnectedInternal = true;
      this.isConnected = true;
      this.retries = 0;
      this.resolve();
      clearTimeout(this.tryConnectTimeout);
      this.connected.next();
    }).catch((err: Error) => {
      this.attemptingConnection = false;
      let message = '';
      if (typeof err === 'string' || err instanceof String) {
        message = err as unknown as string;
      } else if (typeof err.message === 'string') {
        message = err.message;
      }

      if (message.toLowerCase().includes('handshake')) {
        this.handshakeErrorCount++;
        if (this.handshakeErrorCount > 5) {
          console.error(`Handshake error at: ${this.url}`);
          this.handshakeError.next();
          return;
        }
      }

      switch (err.message) {
        case 'Method Not Allowed':
          console.error(`Looks like no SignalR Hub at ${this.url} is implemented on the server.`);
          break;
        default:
          this.tryConnectTimeout = setTimeout(this.tryConnect.bind(this),
            Math.min(this.initialInterval * this.retries * this.retries++, this.maxInterval));
          break;
      }
    });
  }
}
