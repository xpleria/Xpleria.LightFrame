import { JsonNode } from '../json-node';
import { JsonType } from '../json-type';
import { Subscription } from 'rxjs';
import { EventEmitter } from '../event-emitter';

export class SettingsStore {
  private settingsUpdated = new EventEmitter<string>();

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

  constructor(schemaList: any) {
    this.schemaMap = this.parseSchemaList(schemaList);
  }

  /**
   * Cancels the changes made to the values in schemaMap object.
   * Also clears the dirty flags by creating new instances from unchangedSchemaMap for each object in the schemaMap.
   */
  public cancelChanges(): void {
    this.schemaMap = new Map<string, JsonNode>();
    this.unchangedSchemaMap.forEach((value, key) => {this.schemaMap.set(key, JSON.parse(JSON.stringify(value))); });
  }

  /**
   * Registers a callback for the settings updated event.
   * @param callback The callback function to be called when settings are updated.
   */
  public onSettingsUpdated(callback: (value: string) => void): Subscription {
    return this.settingsUpdated.subscribe(callback);
  }

  /**
   * Saves the values from the schema objects to the settings objects and fires the settings
   * updated event.
   */
  public saveSettings(): void {
    this.schemaMap.forEach(schema => {
      if (!this.settings.get(schema.key)) {
        console.error('Key \'' + schema.key + '\' not found in settings object.');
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
    this.schemaMap.forEach((value, key) => {this.unchangedSchemaMap.set(key, JSON.parse(JSON.stringify(value))); });

    // Reset dirty flags
    this.cancelChanges();
  }

  /**
   * Updates the settings object with the values from the given settings object.
   * @param settings An object containing a list of settings objects.
   */
  public updateSettings(settings: {list: any}): void {
    this.settings = new Map<string, any>();

    if (settings.list) {
      for (const key in settings.list) {
        if (settings.list.hasOwnProperty(key)) {
          this.settings.set(key, settings.list[key]);
        }
      }
    }

    this.updateSchemaSettingsObject();
  }

  private fillValues(schema: JsonNode, settings: any): void {
    if (schema.type === JsonType.object) {
      for (const property in schema.properties) {
        if (schema.properties.hasOwnProperty(property)) {
          if (typeof settings[property] !== 'undefined') {
            this.fillValues(schema.properties[property], settings[property]);
          } else if (schema.properties[property].type !== JsonType.object && typeof schema.properties[property].default !== 'undefined') {
            schema.properties[property].value = schema.properties[property].default;
          } else {
            console.warn('Property \'' + property + '\' not found in settings.');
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
  private copyValues(schema: JsonNode, settings: any, path: string, fromSchema = false): void {
    for (const property in schema.properties) {
      if (schema.properties.hasOwnProperty(property)) {
        schema.properties[property].path = path + '.' + property;
        if (typeof settings[property] !== 'undefined') {
          if (!schema.properties[property].title) {
            const title = property.replace( /([A-Z])/g, ' $1' );
            schema.properties[property].title = title.charAt(0).toUpperCase() + title.slice(1);
          }
          if (schema.properties[property].type === JsonType.object) {
            this.copyValues(schema.properties[property], settings[property], schema.properties[property].path, fromSchema);
          } else {
            if (fromSchema) {
              settings[property] = schema.properties[property].value;
            } else {
              schema.properties[property].value = settings[property];
            }
          }
        } else if (schema.properties[property].type !== JsonType.object && typeof schema.properties[property].default !== 'undefined') {
          if (!fromSchema) {
            schema.properties[property].value = schema.properties[property].default;
          }
        } else {
          console.warn('Property \'' + property + '\' not found in settings.');
        }
      }
    }
  }

  /**
   * Initiates the update of the values in the schema object from the settings object.
   */
  private updateSchemaSettingsObject(): void {
    this.schemaMap.forEach(schema => {
      if (this.settings.get(schema.key)) {
        schema.path = schema.title.toLowerCase().replace(/\s+(.)/g, (match, group) => {
          return group.toUpperCase();
        });
        if (schema.type === JsonType.object) {
          this.copyValues(schema, this.settings.get(schema.key), schema.path);
        } else {
          schema.value = this.settings.get(schema.key);
        }
      }
    });

    this.unchangedSchemaMap = new Map<string, JsonNode>();
    this.schemaMap.forEach((value, key) => { this.unchangedSchemaMap.set(key, JSON.parse(JSON.stringify(value))); });
  }

  /**
   * Parses the given array of JSON strings of schema objects and returns a map of schema objects.
   * @param schemaList The array containing the JSON strings of schema objects.
   */
  private parseSchemaList(schemaList: any): Map<string, JsonNode> {
    const schemaMap = new Map<string, JsonNode>();

    for (const key in schemaList) {
      if (schemaList.hasOwnProperty(key)) {
        const schema = JSON.parse(schemaList[key]);
        schema.key = key;
        schemaMap.set(schema.key, schema);
      }
    }

    return schemaMap;
  }
}
