import { ReadOnlyDataStore } from '../stores/read-only-data.store';
import { Dto } from '../dto';
import { BaseDataService } from './base-data.service';

export abstract class ReadOnlyDataService<TDataType extends Dto> extends BaseDataService<TDataType> {
  constructor(hubUrl: string, dataStore: ReadOnlyDataStore<string, TDataType>, autoSubscribeDefault = false,
              setupHubConnection = true, autoReconnect = true) {
    super(hubUrl, dataStore, autoSubscribeDefault, setupHubConnection, autoReconnect);
  }

  public remove(uid: string): boolean {
    return this.dataStore.delete(uid);
  }
}
