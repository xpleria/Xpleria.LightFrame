import { Model } from '../model';
import { DataStore } from '../stores/data.store';
import { ReadOnlyDataService } from './read-only-data.service';

export abstract class DataService<TDataType extends Model> extends ReadOnlyDataService<TDataType> {
  constructor(hubUrl: string, public readonly dataStore: DataStore<string, TDataType>, autoSubscribeDefault = false, setupHubConnection = true,
              autoReconnect = true) {
    super(hubUrl, dataStore, autoSubscribeDefault, setupHubConnection, autoReconnect);
    for (const hubMethod of ['Deleted', 'Updated']) { 
      this.registerHubMethod(hubMethod);
    }
  }

  public add(obj: TDataType): Promise<string> {
    let promise: Promise<string>;

    if (this.hub?.isConnected) {
      promise = this.addToDatabase(obj);
    } else {
      console.error(this.SERVICE_NAME + ' Service: Can not send hub message when disconnected.');
      promise = new Promise<string>((res, rej) => {
        rej(this.SERVICE_NAME + ' Service: Can not send hub message when disconnected.');
      });
    }

    return promise;
  }

  public delete(uid: string): Promise<boolean> {
    let promise: Promise<boolean>;

    if (this.hub?.isConnected) {
      promise = this.deleteFromDatabase(uid);
    } else {
      console.error(this.SERVICE_NAME + ' Service: Can not send hub message when disconnected.');
      promise = new Promise<boolean>((res, rej) => {
        rej(this.SERVICE_NAME + ' Service: Can not send hub message when disconnected.');
      });
    }

    return promise;
  }

  public update(obj: TDataType): Promise<boolean> {
    let promise: Promise<boolean>;

    if (this.hub?.isConnected) {
      promise = this.updateInDatabase(obj);
    } else {
      console.error(this.SERVICE_NAME + ' Service: Can not send hub message when disconnected.');
      promise = new Promise<boolean>((res, rej) => {
        rej(this.SERVICE_NAME + ' Service: Can not send hub message when disconnected.');
      });
    }

    return promise;
  }

  protected added(obj: TDataType): void {
    this.dataStore.add(obj.uid, obj);
  }

  protected deleted(obj: TDataType): void {
    this.dataStore.delete(obj.uid);
  }

  protected initialList(objects: Array<TDataType>): void {
    this.isInitializedInternal = true;
    this.dataStore.initialList(new Map(objects.map(o => [o.uid, o])));
    this.initializedResolve();
  }

  protected addToDatabase(obj: TDataType): Promise<any> {
    if (!this.hub) {
      return new Promise<any>((res, rej) => {
        rej(`${this.name} Service is not initialized`);
      });
    }

    return this.hub.sendMessage('Add', obj);
  }

  protected deleteFromDatabase(uid: string): Promise<any> {
    if (!this.hub) {
      return new Promise<any>((res, rej) => {
        rej(`${this.name} Service is not initialized`);
      });
    }

    return this.hub.sendMessage('Delete', uid);
  }

  protected updateInDatabase(obj: TDataType): Promise<any> {
    if (!this.hub) {
      return new Promise<any>((res, rej) => {
        rej(`${this.name} Service is not initialized`);
      });
    }

    return this.hub.sendMessage('Update', obj);
  }

  protected updated(obj: TDataType): void {
    this.dataStore.update(obj.uid, obj);
  }
}
