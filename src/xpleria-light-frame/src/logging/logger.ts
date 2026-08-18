/* eslint-disable @typescript-eslint/no-unused-vars */
import { ILogger, LogLevel } from '@microsoft/signalr';

export class Logger implements ILogger {
  constructor(protected name: string) {}

  public log(logLevel: LogLevel, message: string): void {
    throw new Error('Method not implemented.');
  }
}
