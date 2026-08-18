import { BaseContainerService } from './base-container.service';

export class VerticalContainerService extends BaseContainerService {
  /**
   * Gets the map of top components.
   */
  public get topComponents() {
    return this.firstComponentStore.components;
  }

  /**
   * Gets the map of bottom components.
   */
  public get bottomComponents() {
    return this.lastComponentStore.components;
  }

  /**
   * Adds a top component.
   */
  public addTopComponent = this.addFirstComponent;

  /**
   * Adds a bottom component.
   */
  public addBottomComponent = this.addLastComponent;

  /**
   * Clears all the top components.
   */
  public clearTopComponent = this.clearFirstComponents;

  /**
   * Clears all the bottom components.
   */
  public clearBottomComponent = this.clearLastComponents;

  /**
   * Deletes a top component.
   */
  public deleteTopComponent = this.deleteFirstComponent;

  /**
   * Deletes a bottom component.
   */
  public deleteBottomComponent = this.deleteLastComponent;
}
