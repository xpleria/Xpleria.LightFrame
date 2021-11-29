import { EventEmitter } from '../event-emitter';
import { Subscription } from 'rxjs';
import { ReadOnlyDataStore } from './read-only-data.store';

/**
 * A class for storing and accessing objects.
 *
 * @typeparam TKey The type of the key to be used.
 * @typeparam TObject The type of the objects to be stored.
 */
export abstract class DataStore<TKey, TObject> extends ReadOnlyDataStore<TKey, TObject> {
  protected updated = new EventEmitter<TObject>();

  /**
   * Creates a Data Store of the type `TObject` with key of type `TKey`.
   */
  constructor(storeName: string, map = new Map<TKey, TObject>()) {
    super(storeName, map);
  }

  public onUpdated(callback: (data: TObject) => void): Subscription {
    return this.updated.subscribe(callback);
  }

  /**
   * Updates an object in the data store.
   * @param key The key of the object.
   * @param object The object that is to be updated.
   */
  public update(key: TKey, object: TObject): this {
    this.items.set(key, object);

    if (!this.items.has(key)) {
      console.warn('Object with key \'' + key + '\' does not exist, adding instead of updating.');
      this.added.next(object);
    } else {
      this.updated.next(object);
    }

    if (this.visibleItems.has(key)) {
      this.visibleItems.set(key, object);
    }

    this.storeUpdated.next();

    return this;
  }
}
