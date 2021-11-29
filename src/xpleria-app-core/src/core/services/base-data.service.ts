import { HubService } from './hub.service';
import { ReadOnlyDataStore } from '../stores/read-only-data.store';
import { Dto } from '../dto';

export abstract class BaseDataService<TDataType extends Dto> extends HubService {
  protected initializedResolve!: (value?: void | PromiseLike<void>) => void;
  protected isInitializedInternal = false;

  public readonly dataStore: ReadOnlyDataStore<string, TDataType>;
  public initialized: Promise<void>;

  public get isInitialized(): boolean {
    return this.isInitializedInternal;
  }

  constructor(hubUrl: string, dataStore: ReadOnlyDataStore<string, TDataType>, autoSubscribeDefault = false,
              setupHubConnection = true, autoReconnect = true) {
    super(dataStore.name, hubUrl, ['Added', 'InitialList'], autoSubscribeDefault, setupHubConnection, autoReconnect);
    this.dataStore = dataStore;
    this.initialized = new Promise<void>((res, rej) => {
      this.initializedResolve = res;
    });
  }

  public getAll(): Array<TDataType> {
    return Array.from(this.dataStore.items.values());
  }

  public getMultiple(lastUpdated: string, count = 0): Promise<Array<TDataType>> {
    // TODO: Get from local data store
    let promise: Promise<Array<TDataType>>;

    if (this.hub?.isConnected) {
      if (!lastUpdated) {
        if (count <= 0) {
          console.warn(this.SERVICE_NAME + ' Service: Invalid arguments for GetMultiple \''
            + lastUpdated + '\', \'' + count + '\', using GetAll.');
          promise = this.hub.sendMessage('GetAll');
        } else {
          promise = this.hub.sendMessage('GetMultiple', count);
        }
      } else {
        if (count < 0) {
          console.warn(this.SERVICE_NAME + ' Service: Invalid argument count for GetMultiple \'' + count + '\', using count = 0.');
          promise = this.hub.sendMessage('GetMultiple', lastUpdated, 0);
        } else {
          promise = this.hub.sendMessage('GetMultiple', lastUpdated, count);
        }
      }
    } else {
      console.error(this.SERVICE_NAME + ' Service: Can not send hub message when disconnected.');
      promise = new Promise<Array<TDataType>>((res, rej) => {
        rej(this.SERVICE_NAME + ' Service: Can not send hub message when disconnected.');
      });
    }

    return promise;
  }

  public getOne(uid: string): TDataType | undefined {
    return this.dataStore.get(uid);
  }

  protected added(obj: TDataType): void {
    this.dataStore.add(`${this.dataStore.size}`, obj);
  }

  protected initialList(objects: Array<TDataType>): void {
    this.isInitializedInternal = true;
    this.dataStore.initialList(new Map(objects.map((o, i) => [`${i}`, o])));
    this.initializedResolve();
  }
}
