/* eslint-disable no-unused-vars */
/* eslint-disable no-shadow */
import { Subscription } from 'rxjs';
import { EventEmitter } from '../core/event-emitter';
import { EventSubscriptionService } from './event-subscription.service';

/**
 * A service that manages mouse, keyboard and focus events gloabally.
 */
export class EventManagerService implements EventSubscriptionService {
  private readonly supportedEvents = new Map<string, Array<string>>();

  private dragEventEmitters = new Map<string, EventEmitter<DragEvent>>();
  private focusEventEmitters = new Map<string, EventEmitter<FocusEvent>>();
  private keyboardEventEmitters = new Map<string, EventEmitter<KeyboardEvent>>();
  private mouseEventEmitters = new Map<string, EventEmitter<MouseEvent>>();

  /**
   * Initializes a new instance of the EventManagerService class.
   */
  constructor() {
    this.supportedEvents.set('dragEvents', Object.values(DragEventType));
    this.supportedEvents.set('focusEvents', Object.values(FocusEventType));
    this.supportedEvents.set('keyboardEvents', Object.values(KeyboardEventType));
    this.supportedEvents.set('mouseEvents', Object.values(MouseEventType));

    for (const dragEvent of Object.values(DragEventType)) {
      this.dragEventEmitters.set(dragEvent, new EventEmitter<DragEvent>());
    }

    for (const focusEvent of Object.values(FocusEventType)) {
      this.focusEventEmitters.set(focusEvent, new EventEmitter<FocusEvent>());
    }

    for (const keyboardEvent of Object.values(KeyboardEventType)) {
      this.keyboardEventEmitters.set(keyboardEvent, new EventEmitter<KeyboardEvent>());
    }

    for (const mouseEvent of Object.values(MouseEventType)) {
      this.mouseEventEmitters.set(mouseEvent, new EventEmitter<MouseEvent>());
    }
  }

  /**
   * A method that executes the callbacks for the drag events.
   * @param eventType The type of drag event that was triggered.
   * @param event The event object.
   */
  public fireDragEvent(eventType: DragEventType | string, event: DragEvent): void {
    if (this.dragEventEmitters.has(eventType)) {
      this.dragEventEmitters.get(eventType)?.next(event);
    } else {
      console.error(`Cannot fire '${ eventType }' under drag events. Event is not supported!`);
    }
  }

  /**
   * A method that executes the callbacks for the focus events.
   * @param eventType The type of focus event that was triggered.
   * @param event The event object.
   */
  public fireFocusEvent(eventType: FocusEventType | string, event: FocusEvent): void {
    if (this.focusEventEmitters.has(eventType)) {
      this.focusEventEmitters.get(eventType)?.next(event);
    } else {
      console.error(`Cannot fire '${ eventType }' under focus events. Event is not supported!`);
    }
  }

  /**
   * A method that executes the callbacks for the keyboard events.
   * @param eventType The type of keyboard event that was triggered.
   * @param event The event object.
   */
  public fireKeyboardEvent(eventType: KeyboardEventType | string, event: KeyboardEvent): void {
    if (this.keyboardEventEmitters.has(eventType)) {
      this.keyboardEventEmitters.get(eventType)?.next(event);
    } else {
      console.error(`Cannot fire '${ eventType }' under keyboard events. Event is not supported!`);
    }
  }

  /**
   * A method that executes the callbacks for the mouse events.
   * @param eventType The type of mouse event that was triggered.
   * @param event The event object.
   */
  public fireMouseEvent(eventType: MouseEventType | string, event: MouseEvent): void {
    if (this.mouseEventEmitters.has(eventType)) {
      this.mouseEventEmitters.get(eventType)?.next(event);
    } else {
      console.error(`Cannot fire '${ eventType }' under mouse events. Event is not supported!`);
    }
  }

  /**
   * Subscribes to the given drag event with a callback.
   * @param eventType The type of drag event to subscribe to.
   * @param method The callback method for the given event.
   */
  public subscribeDragEvent(eventType: DragEventType, method: (event: DragEvent) => void): Subscription | undefined {
    return this.dragEventEmitters.get(eventType)?.subscribe(method);
  }

  /**
   * Subscribes to the given focus event with a callback.
   * @param eventType The type of focus event to subscribe to.
   * @param method The callback method for the given event.
   */
  public subscribeFocusEvent(eventType: FocusEventType, method: (event: FocusEvent) => void): Subscription | undefined {
    return this.focusEventEmitters.get(eventType)?.subscribe(method);
  }

  /**
   * Subscribes to the given keyboard event with a callback.
   * @param eventType The type of keyboard event to subscribe to.
   * @param method The callback method for the given event.
   */
  public subscribeKeyboardEvent(eventType: KeyboardEventType, method: (event: KeyboardEvent) => void): Subscription | undefined {
    return this.keyboardEventEmitters.get(eventType)?.subscribe(method);
  }

  /**
   * Subscribes to the given mouse event with a callback.
   * @param eventType The type of mouse event to subscribe to.
   * @param method The callback method for the given event.
   */
  public subscribeMouseEvent(eventType: MouseEventType, method: (event: MouseEvent) => void): Subscription | undefined {
    return this.mouseEventEmitters.get(eventType)?.subscribe(method);
  }
}

/**
 * An enum for focus events.
 */
export enum DragEventType {
  DragEnter = 'dragenter',
  DragLeave = 'dragleave',
  DragOver = 'dragover',
  Drop = 'drop'
}

/**
 * An enum for focus events.
 */
export enum FocusEventType {
  Blur = 'blur',
  Focus = 'focus'
}

/**
 * An enum for keyboard events.
 */
export enum KeyboardEventType {
  KeyDown = 'keydown',
  KeyPress = 'keypress',
  KeyUp = 'keyup'
}

/**
 * An enum for mouse events.
 */
export enum MouseEventType {
  Click = 'click',
  ContextMenu = 'contextmenu',
  DbClick = 'dbclick',
  MouseDown = 'mousedown',
  MouseEnter = 'mouseenter',
  MouseLeave = 'mouseleave',
  MouseMove = 'mousemove',
  MouseOver = 'mouseover',
  MouseOut = 'mouseout',
  MouseUp = 'mouseup'
}
