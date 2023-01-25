/* eslint-disable @typescript-eslint/no-explicit-any */
import { Subscription } from 'rxjs';
import { EventEmitter } from '../core/event-emitter';

export class UiStore<TObjectType = any> {
  private readonly componentMap = new Map<number, TObjectType>();

  protected storeUpdated = new EventEmitter<void>();

  /**
   * Gets the components in the UI store.
   */
  public get components(): Map<number, TObjectType> {
    return this.componentMap;
  }

  /**
   * Adds a UI component to the store.
   * @param component The UI component to be added.
   */
  public add(component: TObjectType): number {
    this.componentMap.set(this.componentMap.size, component);
    this.storeUpdated.next();

    // size - 1 because size increases after add
    return this.componentMap.size - 1;
  }

  /**
   * Clears the list of UI components.
   */
  public clear(): void {
    this.componentMap?.clear();
    this.storeUpdated.next();
  }

  /**
   * Deletes a UI component given by the key.
   * @param key The key of the UI component that is to be deleted.
   */
  public delete(key: number): boolean {
    const deleted = this.componentMap?.delete(key);
    this.storeUpdated.next();
    return deleted;
  }

  /**
   * Gets the UI component given by the key.
   * @param key The key of the UI component that is to be fetched.
   */
  public get get(): (key: number) => TObjectType | undefined {
    return this.componentMap?.get.bind(this.componentMap);
  }

  public onStoreUpdated(callback: () => void): Subscription {
    return this.storeUpdated.subscribe(callback);
  }
}
