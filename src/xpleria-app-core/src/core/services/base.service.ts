import { Subscription } from 'rxjs';
import { EventEmitter } from '../event-emitter';

/**
 * A base class for a service.
 */
export abstract class BaseService {
  /**
   * Gets a value indicating whether the service is connected to the data source.
   */
  public get isConnected(): boolean {
    return false;
  }

  /**
   * Gets a value indicating whether the service is in the process of connecting to the data source.
   */
  public get isConnecting(): boolean {
    return false;
  }

  /**
   * Gets the name of the service.
   */
  public get name(): string {
    return this.SERVICE_NAME;
  }

  /**
   * Initializes a new instance of the BaseService class.
   * @param SERVICE_NAME The name of the service.
   * @param handlers A list of handler method names that the service implements.
   */
  constructor(protected SERVICE_NAME = '- override or set SERVICE_NAME -') { }

  public abstract onConnected(callback: () => void): Subscription;

  public abstract onDisconnected(callback: () => void): Subscription;

  /**
   * Attempts to reconnect when disconnected.
   */
  public abstract retryConnection(): void;
}
