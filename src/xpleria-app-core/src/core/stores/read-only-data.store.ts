import { EventEmitter } from '../event-emitter';
import { Subscription } from 'rxjs';

/**
 * A class for storing and accessing objects.
 *
 * @typeparam TKey The type of the key to be used.
 * @typeparam TObject The type of the objects to be stored.
 */
export abstract class ReadOnlyDataStore<TKey, TObject> {
  private storeNameInternal = '';

  protected added = new EventEmitter<TObject>();
  protected cleared = new EventEmitter<void>();
  protected deleted = new EventEmitter<TObject>();
  protected hidden = new EventEmitter<TObject>();
  protected initialized = new EventEmitter<Array<TObject>>();
  protected objectDeselected = new EventEmitter<TObject>();
  protected objectSelected = new EventEmitter<TObject>();
  protected shown = new EventEmitter<TObject>();
  protected storeUpdated = new EventEmitter<void>();

  protected storeNameLower = '';
  protected storeNamePlural = '';
  protected storeNamePluralLower = '';
  protected storeNameCamelCased = '';
  protected storeNameCamelHyphenated = '';

  protected multiSelectEnabledInternal = false;
  protected selectedObjectsInternal = new Map<TKey, TObject>();

  protected get storeName(): string {
    return this.storeNameInternal;
  }

  protected set storeName(value: string) {
    this.storeNameInternal = value;
    this.storeNameLower = value.toLowerCase();
    this.storeNamePlural = value + 's';
    this.storeNamePluralLower = this.storeNamePlural.toLowerCase();
    this.storeNameCamelCased = ReadOnlyDataStore.camelize(value);
    this.storeNameCamelHyphenated = ReadOnlyDataStore.decamelize(this.storeNameCamelCased, '-');
  }

  public readonly items: Map<TKey, TObject>;
  public readonly visibleItems: Map<TKey, TObject>;

  public get name(): string {
    return this.storeName;
  }

  public get nameLower(): string {
    return this.storeNameLower;
  }

  public get namePlural(): string {
    return this.storeNamePlural;
  }

  public get namePluralLower(): string {
    return this.storeNamePluralLower;
  }

  public get nameCamelCased(): string {
    return this.storeNameCamelCased;
  }

  public get nameCamelHyphenated(): string {
    return this.storeNameCamelHyphenated;
  }

  public get: (id: TKey) => TObject | undefined;
  public has: (id: TKey) => boolean;
  public forEach: (callbackfn: (value: TObject, key: TKey, map: Map<TKey, TObject>) => void, thisArg?: any) => void;
  public forEachVisible: (callbackfn: (value: TObject, key: TKey, map: Map<TKey, TObject>) => void, thisArg?: any) => void;

  public get selectedObjects(): Array<TObject> {
    return Array.from(this.selectedObjectsInternal.values());
  }

  public get selectedObjectKeys(): Array<TKey> {
    return Array.from(this.selectedObjectsInternal.keys());
  }

  public get size(): number {
    return this.items.size;
  }

  /**
   * Creates a Data Store of the type `TObject` with key of type `TKey`.
   */
  constructor(storeName = '- override or set store name -', map = new Map<TKey, TObject>()) {
    this.storeName = storeName;
    this.items = new Map(map);
    this.visibleItems = new Map(map);
    this.get = this.items.get.bind(this.items);
    this.has = this.items.has.bind(this.items);
    this.forEach  = this.items.forEach.bind(this.items);
    this.forEachVisible  = this.visibleItems.forEach.bind(this.visibleItems);
  }

  /**
   * Adds an object to the data store with the given key.
   * @param key The unique key of the object.
   * @param object The object to be added.
   * @param visible Whether the object should be visible after add.
   */
  public add(key: TKey, object: TObject, visible = true): this {
    this.addItem(key, object, visible);

    this.added.next(object);
    this.storeUpdated.next();

    return this;
  }

  public clear(): void {
    this.items.clear();
    this.visibleItems.clear();
    this.cleared.next();
    this.storeUpdated.next();
  }

  /**
   * Returns a copy of the map of the items in the data store.
   */
  public copyMap(): Map<TKey, TObject> {
    return new Map<TKey, TObject>(this.items);
  }

  /**
   * Creates a copy of the given object.
   * @param obj The object to be copied.
   */
  public abstract copyObject(obj: TObject): TObject;

  /**
   * Returns a copy of the map of the visible items in the data store.
   */
  public copyVisibleItemsMap(): Map<TKey, TObject> {
    return new Map(this.visibleItems);
  }

  /**
   * Deletes an object from the data store.
   * @param key The key of the object that is to be deleted.
   */
  public delete(key: TKey): boolean {
    if (!this.items.has(key)) {
      console.error('Object with key \'' + key + '\' was not found, cannot delete.');
      return false;
    }

    this.deleted.next(this.items.get(key));

    this.visibleItems.delete(key);
    const deleted = this.items.delete(key);

    this.storeUpdated.next();

    return deleted;
  }

  /**
   * Removes the object with the given key from the list of selected objects.
   * @param key The key of the object that is to be marked as deselected.
   * @returns Returns true if the object is found and was previously selected.
   */
  public deselect(key: TKey): boolean {
    // Not selected
    if (!this.selectedObjectsInternal.has(key)) {
      return false;
    }

    const object = this.items.get(key);
    if (!object) {
      console.error('Object with key \'' + key + '\' does not exist, cannot select object.');
      return false;
    }

    this.selectedObjectsInternal.delete(key);
    this.objectDeselected.next(object);
    this.storeUpdated.next();
    return true;
  }

  public deselectAll(): void {
    for (const key of this.selectedObjectsInternal.keys()) {
      this.deselect(key);
    }
  }

  public disableMultiSelect(): void {
    this.multiSelectEnabledInternal = false;
    if (this.selectedObjectsInternal.size > 1) {
      // Deselect all if more than one object is selected.
      for (const key of this.selectedObjectsInternal.keys()) {
        this.deselect(key);
      }
    }
  }

  public enableMultiSelect(): void {
    this.multiSelectEnabledInternal = true;
  }

  /**
   * Exports the data in the data store as a JSON array.
   */
  public exportJson(): void {
    if (this.size === 0) {
      return;
    }

    const jsonContent = 'data:text/json;charset=utf-8,' + JSON.stringify(Array.from(this.items.values()), null, 4);
    const element = document.createElement('a');
    element.setAttribute('href', jsonContent);
    element.setAttribute('download', this.storeNameCamelHyphenated + '.json');
    element.style.display = 'none';
    document.body.appendChild(element);
    element.click();

    document.body.removeChild(element);
  }

  /**
   * Sets the object as hidden.
   * @param key The key of the object that is to be hidden.
   * @returns Returns true if the object with the given key was found in list of visible items and was successfully made hidden.
   */
  public hide(key: TKey): boolean {
    const object = this.items.get(key);

    if (typeof object !== 'undefined' && this.visibleItems.has(key)) {
      const deleted = this.visibleItems.delete(key);
      this.hidden.next(object);
      return deleted;
    } else {
      console.error('Object with key \'' + key + '\' does not exist, cannot hide object.');
      return false;
    }
  }

  /**
   * Finds the key of the given object. Returns undefined if not found.
   * @param object The object whose key is to be searched.
   */
  public find(object: TObject): TKey | undefined {
    return Array.from(this.items.keys()).find(k => this.items.get(k) === object);
  }

  /**
   * Clears the existing list of objects and updates the object list from the given map.
   * @param map The map containing the new list of objects.
   */
  public initialList(map: Map<TKey, TObject>): void {
    this.items.clear();
    this.visibleItems.clear();
    this.cleared.next();

    map.forEach((value, key) => {
      this.addItem(key, value);
    });

    this.initialized.next(new Array(...map.values()));
    this.storeUpdated.next();
  }

  public onAdded(callback: (data: TObject) => void): Subscription {
    return this.added.subscribe(callback);
  }

  public onCleared(callback: () => void): Subscription {
    return this.cleared.subscribe(callback);
  }

  public onDeleted(callback: (data: TObject) => void): Subscription {
    return this.deleted.subscribe(callback);
  }

  public onHidden(callback: (data: TObject) => void): Subscription {
    return this.hidden.subscribe(callback);
  }

  public onInitialized(callback: (dataList: Array<TObject>) => void): Subscription {
    return this.initialized.subscribe(callback);
  }

  public onObjectDeselected(callback: (data: TObject) => void): Subscription {
    return this.objectDeselected.subscribe(callback);
  }

  public onObjectSelected(callback: (data: TObject) => void): Subscription {
    return this.objectSelected.subscribe(callback);
  }

  public onShown(callback: (data: TObject) => void): Subscription {
    return this.shown.subscribe(callback);
  }

  public onStoreUpdated(callback: () => void): Subscription {
    return this.storeUpdated.subscribe(callback);
  }

  /**
   * Adds the object with the given key to the list of selected objects.
   * @param key The key of the object that is to be marked as selected.
   * @returns Returns true if the object is found and was previously not selected.
   */
  public select(key: TKey): boolean {
    // Already selected
    if (this.selectedObjectsInternal.has(key)) {
      return false;
    }

    const object = this.items.get(key);
    if (!object) {
      console.error('Object with key \'' + key + '\' does not exist, cannot select object.');
      return false;
    }

    if (!this.multiSelectEnabledInternal) {
      for (const key of this.selectedObjectsInternal.keys()) {
        this.deselect(key);
      }
    }

    this.selectedObjectsInternal.set(key, object);
    this.objectSelected.next(object);
    this.storeUpdated.next();

    return true;
  }

  public selectAll(): void {
    for (const key of this.items.keys()) {
      this.select(key);
    }
  }

  /**
   * Sets the object as visible.
   * @param key The key of the object that is to be shown.
   * @returns Returns true if the object with the given key was found in list of items and was successfully made visible.
   */
  public show(key: TKey): boolean {
    const object = this.items.get(key);

    if (typeof object !== 'undefined') {
      this.visibleItems.set(key, object);
      this.shown.next(object);
      return true;
    } else {
      console.error('Object with key \'' + key + '\' does not exist, cannot show object.');
      return false;
    }
  }

  /**
   * Toggles the selection status of the object given by the key.
   * @param key The key of the object whose selectin status is to be toggled.
   * @returns Returns true if the object is found.
   */
  public toggleSelect(key: TKey): boolean {
    if (this.selectedObjectsInternal.has(key)) {
      return this.deselect(key);
    } else {
      return this.select(key);
    }
  }

  protected addItem(key: TKey, object: TObject, visible = true): void {
    if (this.items.has(key)) {
      console.warn('Object with key \'' + key + '\' already exists, overwriting object.');
    }

    this.items.set(key, object);

    if (visible) {
      this.visibleItems.set(key, object);
    }
  }

  
  /**
   * Converts the given string to camel case.
   * @param str The string to be camelized. The seperator can be a space, hyphen or an underscore.
   * @param capitalizeFirstLetter A value indicating whether the first letter is to be capitalized.
   */
  protected static camelize(str: string, capitalizeFirstLetter = false): string {
    const camelCase = str.replace(/^([A-Z])|[\s-_]+(\w)/g, (match, p1, p2, offset) => {
        return p2 ? p2.toUpperCase() : p1.toLowerCase();
    });

    if (capitalizeFirstLetter) {
      return camelCase.charAt(0).toUpperCase() + camelCase.slice(1);
    }

    return camelCase;
  }

  /**
   * Decamelizes the given camel case string with the given separator.
   * @param str The string to be decamelized.
   * @param separator The separator to be used after decamelizations.
   */
  protected static decamelize(str: string, separator: string): string {
    return str
          .replace(/([a-z\d])([A-Z])/g, '$1' + separator + '$2')
          .replace(/([A-Z]+)([A-Z][a-z\d]+)/g, '$1' + separator + '$2')
          .toLowerCase();
  }
}
