import { Subject, Subscription } from 'rxjs';

export class EventEmitter<TDataType> {
  private subject: Subject<TDataType>;

  constructor() {
    this.subject = new Subject();
  }

  public next(data?: TDataType): void {
    this.subject.next(data);
  }

  public subscribe(callback: (data: TDataType) => void): Subscription {
    return this.subject.subscribe({
      next: data => callback(data),
      error: () => {}
    });
  }
}
