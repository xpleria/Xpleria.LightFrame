/* eslint-disable @typescript-eslint/no-explicit-any */
import { Subscription } from 'rxjs';
import { EventEmitter } from '../core/event-emitter';
import { UiStore } from './ui.store';

export class BaseContainerService {
  protected updated = new EventEmitter<void>();

  protected readonly firstComponentStore = new UiStore();
  protected readonly centerComponentStore = new UiStore();
  protected readonly lastComponentStore = new UiStore();

  protected readonly addFirstComponent: (component: any) => number = this.firstComponentStore.add.bind(this.firstComponentStore);
  protected readonly addLastComponent: (component: any) => number = this.lastComponentStore.add.bind(this.lastComponentStore);

  protected readonly clearFirstComponents: () => void = this.firstComponentStore.clear.bind(this.firstComponentStore);
  protected readonly clearLastComponents: () => void = this.lastComponentStore.clear.bind(this.lastComponentStore);

  protected readonly deleteFirstComponent: (key: number) => boolean = this.firstComponentStore.delete.bind(this.firstComponentStore);
  protected readonly deleteLastComponent: (key: number) => boolean = this.lastComponentStore.delete.bind(this.lastComponentStore);

  protected serviceName = '- override or set service name -';

  /**
   * Adds a center component.
   */
  public readonly addCenterComponent = this.centerComponentStore.add.bind(this.centerComponentStore);

  /**
   * Clears all the center components.
   */
  public readonly clearCenterComponents = this.centerComponentStore.clear.bind(this.centerComponentStore);

  /**
   * Deletes a center component.
   */
  public readonly deleteCenterComponent = this.centerComponentStore.delete.bind(this.centerComponentStore);

  /**
   * Gets the list of center components.
   */
  public get centerComponents(): Map<number, any> {
    return this.centerComponentStore.components;
  }

  constructor() {
    this.firstComponentStore.onStoreUpdated(() => this.fireUpdate());
    this.centerComponentStore.onStoreUpdated(() => this.fireUpdate());
    this.lastComponentStore.onStoreUpdated(() => this.fireUpdate());
  }

  public fireUpdate(): void {
    this.updated.next();
  }

  /**
   * Clears all components.
   */
  public clear(): void {
    this.clearFirstComponents();
    this.clearCenterComponents();
    this.clearLastComponents();
  }

  public onUpdated(callback: () => void): Subscription {
    return this.updated.subscribe(callback);
  }
}
