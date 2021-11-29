import { BaseService } from './base.service';
import { ConnectionHealthType } from '../connection-health-type';
import { Subscription } from 'rxjs';
import { EventEmitter } from '../event-emitter';

export class ServiceManagerService {
  private appHealthInternal = ConnectionHealthType.Yellow;
  private appHealthUpdated = new EventEmitter<ConnectionHealthType>();
  private connections = 0;

  public services = new Array<BaseService>();

  constructor() { }

  public get appHealth(): ConnectionHealthType {
    return this.appHealthInternal;
  }

  public add(service: BaseService): void {
    this.services.push(service);
    service.onConnected(() => this.recalculateConnections());
    service.onDisconnected(() => this.recalculateConnections());

    this.recalculateConnections();
    setTimeout(() => {
      this.sortArray(this.services);
    }, 200);
  }

  public onAppHealthUpdated(callback: (appHealth: ConnectionHealthType) => void): Subscription {
    return this.appHealthUpdated.subscribe(callback);
  }

  public retryConnection(): void {
    this.services.forEach(hubService => {
      if (!hubService.isConnected) {
        hubService.retryConnection();
      }
    });
  }

  public sortArray(serviceArray: Array<BaseService>): void {
    serviceArray.sort((a, b) => {
      const nameA = a.name.toLowerCase();
      const nameB = b.name.toLowerCase();
      if (!nameA || ! nameB) {
        return 0;
      }

      if (nameA < nameB) {
        return -1;
      }

      if (nameA > nameB) {
        return 1;
      }

      return 0;
    });
  }

  protected recalculateConnections(): void {
    this.connections = 0;
    for (const service of this.services) {
      if (service.isConnected) {
        this.connections++;
      }
    }

    this.updateAppHealth();
  }

  private updateAppHealth(): void {
    if (this.connections === this.services.length) {
      this.appHealthInternal = ConnectionHealthType.Green;
    } else if (this.connections === 0) {
      this.appHealthInternal = ConnectionHealthType.Red;
    } else {
      this.appHealthInternal = ConnectionHealthType.Yellow;
    }

    this.appHealthUpdated.next(this.appHealthInternal);
  }
}
