import { ILogger, LogLevel } from '@aspnet/signalr';

export class Logger implements ILogger {
  constructor(protected name: string) {}

  log(logLevel: LogLevel, message: string): void {
    throw new Error('Method not implemented.');
  }
}
