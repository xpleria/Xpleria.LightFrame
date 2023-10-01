import { BaseService } from './base.service';
import { StateColor } from './state-color';
import { Subscription } from 'rxjs';
import { EventEmitter } from '../core/event-emitter';

export class ServiceManagerService {
  private appHealthInternal = StateColor.Yellow;
  private appHealthUpdated = new EventEmitter<StateColor>();
  private connections = 0;

  public services = new Array<BaseService>();

  public get appHealth(): StateColor {
    return this.appHealthInternal;
  }

  public add(service: BaseService): void {
    this.services.push(service);
    service.onConnected(() => this.recalculateConnections());
    service.onDisconnected(() => this.recalculateConnections());

    this.recalculateConnections();
    setTimeout(() => {
      this.sortArray(this.services);
    }, 0);
  }

  public onAppHealthUpdated(callback: (appHealth: StateColor) => void): Subscription {
    return this.appHealthUpdated.subscribe(callback);
  }

  public retryConnection(): void {
    this.services.forEach((hubService) => {
      if (!hubService.isConnected) {
        hubService.retryConnection();
      }
    });
  }

  // TODO: Use utils
  public sortArray(serviceArray: Array<BaseService>): void {
    serviceArray.sort((a, b) => {
      const nameA = a.name.toLowerCase();
      const nameB = b.name.toLowerCase();
      if (!nameA || !nameB) {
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
      this.appHealthInternal = StateColor.Green;
    } else if (this.connections === 0) {
      this.appHealthInternal = StateColor.Red;
    } else {
      this.appHealthInternal = StateColor.Yellow;
    }

    this.appHealthUpdated.next(this.appHealthInternal);
  }
}
