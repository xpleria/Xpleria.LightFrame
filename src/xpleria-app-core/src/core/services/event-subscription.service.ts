import { Subscription } from "rxjs";
import { FocusEventType, KeyboardEventType, MouseEventType } from "./event-manager.service";

/**
 * A service that enables subscriptions of global mouse, keyboard and focus events.
 */
export interface EventSubscriptionService {
  /**
   * Subscribes to the given focus event with a callback.
   * @param eventType The type of focus event to subscribe to.
   * @param method The callback method for the given event.
   */
   subscribeFocusEvent(eventType: FocusEventType, method: (event: FocusEvent) => void): Subscription | undefined;

  /**
   * Subscribes to the given keyboard event with a callback.
   * @param eventType The type of keyboard event to subscribe to.
   * @param method The callback method for the given event.
   */
  subscribeKeyboardEvent(eventType: KeyboardEventType, method: (event: KeyboardEvent) => void): Subscription | undefined;

  /**
   * Subscribes to the given mouse event with a callback.
   * @param eventType The type of mouse event to subscribe to.
   * @param method The callback method for the given event.
   */
  subscribeMouseEvent(eventType: MouseEventType, method: (event: MouseEvent) => void): Subscription | undefined;
}
