import { JsonNode } from '../json/json-node';
import { JsonType } from '../json/json-type';
import { Subscription } from 'rxjs';
import { EventEmitter } from '../core/event-emitter';

/**
 * A settings object that the server reported as changed (`SettingsChanged` hub method).
 */
export interface SettingsChange {
  /** The fully qualified name of the settings type. */
  key: string;
  /** The new settings object. */
  value: unknown;
}

export class SettingsStore {
  private settingsUpdated = new EventEmitter<string>();
  private settingsChanged = new EventEmitter<SettingsChange>();

  // TODO:
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  public settings = new Map<string, any>();
  public schemaMap: Map<string, JsonNode>;
  public unchangedSchemaMap = new Map<string, JsonNode>();

  /**
   * Returns a value indicating whether the user has changed any of the settings.
   */
  public get isDirty(): boolean {
    let isDirty = false;
    this.schemaMap.forEach((value, key) => {
      if (JSON.stringify(this.unchangedSchemaMap.get(key)) !== JSON.stringify(value)) {
        isDirty = true;
        return;
      }
    });

    return isDirty;
  }

  // TODO:
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  constructor(schemaList: any) {
    this.schemaMap = this.parseSchemaList(schemaList);
  }

  /**
   * Cancels the changes made to the values in schemaMap object.
   * Also clears the dirty flags by creating new instances from unchangedSchemaMap for each object in the schemaMap.
   */
  public cancelChanges(): void {
    this.schemaMap = new Map<string, JsonNode>();
    this.unchangedSchemaMap.forEach((value, key) => {
      this.schemaMap.set(key, JSON.parse(JSON.stringify(value)));
    });
  }

  /**
   * Registers a callback for the settings updated event.
   * @param callback The callback function to be called when settings are updated.
   */
  public onSettingsUpdated(callback: (value: string) => void): Subscription {
    return this.settingsUpdated.subscribe(callback);
  }

  /**
   * Registers a callback for settings changed by the server (`SettingsChanged` hub method).
   * @param callback The callback function, called with the key and the new settings object.
   */
  public onSettingsChanged(callback: (change: SettingsChange) => void): Subscription {
    return this.settingsChanged.subscribe(callback);
  }

  /**
   * Stores a settings object reported by the server and raises the settings changed event.
   * Only `settings` is updated: the schema form and any unsaved edits are left as they are.
   * Call `updateSettings` to rebuild the form from a full `SettingsUpdated` payload.
   * @param key The fully qualified settings type name.
   * @param settings The new settings object.
   */
  public applySettingsChanged(key: string, settings: unknown): void {
    this.settings.set(key, settings);
    this.settingsChanged.next({ key, value: settings });
  }

  /**
   * Saves the values from the schema objects to the settings objects and fires the settings
   * updated event.
   */
  public saveSettings(): void {
    this.schemaMap.forEach((schema) => {
      if (!this.settings.get(schema.key)) {
        console.error(`Key '${ schema.key }' not found in settings object.`);
      }

      if (JSON.stringify(this.unchangedSchemaMap.get(schema.key)) !== JSON.stringify(schema)) {
        if (schema.type === JsonType.object) {
          this.copyValues(schema, this.settings.get(schema.key), 'root', true);
        } else {
          this.settings.set(schema.key, schema.value);
        }

        // Updated Settings: this.settings.get(schema.key)
        this.settingsUpdated.next(schema.key);
      }
    });

    this.unchangedSchemaMap = new Map<string, JsonNode>();
    this.schemaMap.forEach((value, key) => {
      this.unchangedSchemaMap.set(key, JSON.parse(JSON.stringify(value)));
    });

    // Reset dirty flags
    this.cancelChanges();
  }

  /**
   * Updates the settings object with the values from the given settings object.
   * @param settings An object containing a list of settings objects.
   */
  // TODO:
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  public updateSettings(settings: {list: any}): void {
    // TODO:
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    this.settings = new Map<string, any>();

    if (settings.list) {
      for (const key in settings.list) {
        if (Object.prototype.hasOwnProperty.call(settings.list, key)) {
          this.settings.set(key, settings.list[key]);
        }
      }
    }

    this.updateSchemaSettingsObject();
  }

  // TODO:
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  private fillValues(schema: JsonNode, settings: any): void {
    if (schema.type === JsonType.object) {
      for (const property in schema.properties) {
        if (Object.prototype.hasOwnProperty.call(schema.properties, property)) {
          if (typeof settings[property] !== 'undefined') {
            this.fillValues(schema.properties[property], settings[property]);
          } else if (schema.properties[property].type !== JsonType.object && typeof schema.properties[property].default !== 'undefined') {
            schema.properties[property].value = schema.properties[property].default;
          } else {
            console.warn(`Property '${ property }' not found in settings.`);
          }
        }
      }
    } else {
      schema.value = settings;
    }
  }

  /**
   * Recursive function, copies values from the schema object to the settings object or vice versa.
   * @param schema The current JSON node.
   * @param settings The settings object.
   * @param path The path of properties of the current settings property.
   * @param fromSchema Whether to copy values from the schema object to the settings object or vice versa.
   */
  // TODO:
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  private copyValues(schema: JsonNode, settings: any, path: string, fromSchema = false): void {
    for (const property in schema.properties) {
      if (Object.prototype.hasOwnProperty.call(schema.properties, property)) {
        schema.properties[property].path = `${path }.${ property}`;
        if (typeof settings[property] !== 'undefined') {
          if (!schema.properties[property].title) {
            const title = property.replace(/([A-Z])/g, ' $1');
            schema.properties[property].title = title.charAt(0).toUpperCase() + title.slice(1);
          }
          if (schema.properties[property].type === JsonType.object) {
            this.copyValues(schema.properties[property], settings[property], schema.properties[property].path, fromSchema);
          } else if (fromSchema) {
            settings[property] = schema.properties[property].value;
          } else {
            schema.properties[property].value = settings[property];
          }
        } else if (schema.properties[property].type !== JsonType.object && typeof schema.properties[property].default !== 'undefined') {
          if (!fromSchema) {
            schema.properties[property].value = schema.properties[property].default;
          }
        } else {
          console.warn(`Property '${ property }' not found in settings.`);
        }
      }
    }
  }

  /**
   * Initiates the update of the values in the schema object from the settings object.
   */
  private updateSchemaSettingsObject(): void {
    this.schemaMap.forEach((schema) => {
      if (this.settings.get(schema.key)) {
        schema.path = (schema.title ?? schema.key).toLowerCase().replace(/\s+(.)/g, (match, group) => group.toUpperCase());
        if (schema.type === JsonType.object) {
          this.copyValues(schema, this.settings.get(schema.key), schema.path);
        } else {
          schema.value = this.settings.get(schema.key);
        }
      }
    });

    this.unchangedSchemaMap = new Map<string, JsonNode>();
    this.schemaMap.forEach((value, key) => {
      this.unchangedSchemaMap.set(key, JSON.parse(JSON.stringify(value)));
    });
  }

  /**
   * Parses the given array of JSON strings of schema objects and returns a map of schema objects.
   * @param schemaList The array containing the JSON strings of schema objects.
   */
  // TODO:
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  private parseSchemaList(schemaList: any): Map<string, JsonNode> {
    const schemaMap = new Map<string, JsonNode>();

    for (const key in schemaList) {
      if (Object.prototype.hasOwnProperty.call(schemaList, key)) {
        const schema = JSON.parse(schemaList[key]);
        schema.key = key;
        schemaMap.set(schema.key, schema);
      }
    }

    return schemaMap;
  }
}
