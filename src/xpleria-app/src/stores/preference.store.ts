export class PreferenceStore {
  private static keyPrefixes = new Array<string>();
  private keys = new Array<string>();
  private disposed = false;

  constructor(private keyPrefix = 'def', private storageService = localStorage) {
    if (PreferenceStore.keyPrefixes.includes(keyPrefix)) {
      throw new Error('Key prefix \'' + keyPrefix + '\' already exists!');
    }

    PreferenceStore.keyPrefixes.push(keyPrefix);
  }

  /**
   * Empties the list associated with the object of all key/value pairs, if there are any.
   */
  public clear(): void {
    if (this.disposed) {
      throw new Error('Preference Store \'' + this.keyPrefix + '\': Object already disposed.');
    }

    for (const key of this.keys) {
      this.storageService.removeItem(key);
    }
  }

  public dispose(): void {
    this.disposed = true;
    const index = PreferenceStore.keyPrefixes.indexOf(this.keyPrefix);

    if (index !== -1) {
      PreferenceStore.keyPrefixes.splice(index, 1);
    }
  }

  /**
   * Returns the current value associated with the given key,
   * or null if the given key does not exist in the list associated with the object.
   * @param key The key of the item to be fetched.
   */
  public getItem(key: string): string | null {
    if (this.disposed) {
      throw new Error('Preference Store \'' + this.keyPrefix + '\': Object already disposed.');
    }

    return this.storageService.getItem(this.keyPrefix + '.' + key);
  }

  /**
   * Returns the name of the nth key in the list, or null if n is greater than or equal to the number of key/value pairs in the object.
   * @param index The index in the array, from which to fetch the key.
   */
  public key(index: number): string | null {
    if (this.disposed) {
      throw new Error('Preference Store \'' + this.keyPrefix + '\': Object already disposed.');
    }

    return this.storageService.key(index);
  }

  /**
   * Returns the number of key/value pairs currently present in the list associated with the object.
   */
  public get length(): number {
    if (this.disposed) {
      throw new Error('Preference Store \'' + this.keyPrefix + '\': Object already disposed.');
    }

    return this.storageService.length;
  }

  /**
   * Removes the key/value pair with the given key from the list associated with the object, if a key/value pair with the given key exists.
   * @param key The key of the item to be removed.
   */
  public removeItem(key: string): void {
    if (this.disposed) {
      throw new Error('Preference Store \'' + this.keyPrefix + '\': Object already disposed.');
    }

    if (this.keys.includes(key)) {
      this.keys.splice(this.keys.indexOf(key), 1);
    }

    return this.storageService.removeItem(this.keyPrefix + '.' + key);
  }

  /**
   * Sets the value of the pair identified by key to value, creating a new key/value pair if none existed for key previously.
   * @param key The key of the item.
   * @param value The value of the item.
   */
  public setItem(key: string, value: string): void {
    if (this.disposed) {
      throw new Error('Preference Store \'' + this.keyPrefix + '\': Object already disposed.');
    }

    key = this.keyPrefix + '.' + key;
    if (!this.keys.includes(key)) {
      this.keys.push(key);
    }

    this.storageService.setItem(key, value);
  }
}
