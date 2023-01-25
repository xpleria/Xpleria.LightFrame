/* eslint-disable @typescript-eslint/no-explicit-any */
import { BaseContainerService } from './base-container.service';

export class HorizontalContainerService extends BaseContainerService {
  /**
   * Gets the map of left components.
   */
  public get leftComponents(): Map<number, any> {
    return this.firstComponentStore.components;
  }

  /**
   * Gets the map of right components.
   */
  public get rightComponents(): Map<number, any> {
    return this.lastComponentStore.components;
  }

  /**
   * Adds a left component.
   */
  public addLeftComponent = this.addFirstComponent;

  /**
   * Adds a right component.
   */
  public addRightComponent = this.addLastComponent;

  /**
   * Clears all the left components.
   */
  public clearLeftComponent = this.clearFirstComponents;

  /**
   * Clears all the rightt components.
   */
  public clearRightComponent = this.clearLastComponents;

  /**
   * Deletes a left component.
   */
  public deleteLeftComponent = this.deleteFirstComponent;

  /**
   * Deletes a right component.
   */
  public deleteRightComponent = this.deleteLastComponent;
}
