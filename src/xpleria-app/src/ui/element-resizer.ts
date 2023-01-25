/* eslint-disable @typescript-eslint/no-explicit-any */
/* eslint-disable no-magic-numbers */
import { Subscription } from 'rxjs';
import { EventEmitter } from '../core/event-emitter';
import { MouseEventType } from '../core/services/event-manager.service';
import { EventSubscriptionService } from '../core/services/event-subscription.service';

export class ElementResizer {
  protected internal = 260;
  protected updated = new EventEmitter<number>();
  protected isMouseDown = false;
  protected max = 600;
  protected min = 200;
  protected oldBodyCursor = '';
  protected eventScreenX = 0;
  protected eventScreenY = 0;
  protected screenX = 0;
  protected screenY = 0;
  protected startValue = 0;
  protected mouseMoveSubscription: Subscription | undefined;
  protected mouseUpSubscription: Subscription | undefined;
  protected throttleTimeoutId: any;

  public throttleTimeout = 40;

  public get value(): number {
    return this.internal;
  }

  public set value(value: number) {
    let cappedValue = value;
    if (cappedValue < this.min) {
      if (this.internal === this.min) {
        return;
      }

      cappedValue = this.min;
    } else if (cappedValue > this.max) {
      if (this.internal === this.max) {
        return;
      }

      cappedValue = this.max;
    }

    this.internal = cappedValue;
    this.updated.next(cappedValue);
  }

  constructor(protected eventSubscriptionService: EventSubscriptionService, public inverse = false, public vertical = true) {
  }

  public handleMouseDown(event: MouseEvent) {
    this.mouseDownHandler(event);
  }

  public onUpdated(callback: (value: number) => void): Subscription {
    return this.updated.subscribe(callback);
  }

  public setMax(value: number): void {
    this.max = value;
  }

  public setMin(value: number): void {
    this.min = value;
  }

  protected mouseDownHandler(event: MouseEvent): void {
    if (this.isMouseDown) {
      return;
    }

    this.isMouseDown = true;
    this.screenX = event.screenX;
    this.screenY = event.screenY;
    this.startValue = this.value;
    this.mouseMoveSubscription = this.eventSubscriptionService.subscribeMouseEvent(MouseEventType.MouseMove, (e) => this.mouseMoveHandler(e));
    this.mouseUpSubscription = this.eventSubscriptionService.subscribeMouseEvent(MouseEventType.MouseUp, (e) => this.mouseUpHandler(e));
    this.oldBodyCursor = document.body.style.cursor;
    if (this.vertical) {
      document.body.style.cursor = 'row-resize';
    } else {
      document.body.style.cursor = 'col-resize';
    }
  }

  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  protected mouseUpHandler(event: MouseEvent): void {
    if (!this.isMouseDown) {
      return;
    }

    this.isMouseDown = false;
    this.mouseMoveSubscription?.unsubscribe();
    this.mouseUpSubscription?.unsubscribe();
    document.body.style.cursor = this.oldBodyCursor;
  }

  protected mouseMoveHandler(event: MouseEvent): void {
    if (!this.throttleTimeoutId) {
      this.throttleTimeoutId = setTimeout(() => {
        const delta = this.vertical ? this.eventScreenY - this.screenY : this.eventScreenX - this.screenX;
        this.value = this.startValue + delta * (this.inverse ? -1 : 1);
        this.throttleTimeoutId = undefined;
      }, this.throttleTimeout);
    }

    this.eventScreenX = event.screenX;
    this.eventScreenY = event.screenY;
  }
}
