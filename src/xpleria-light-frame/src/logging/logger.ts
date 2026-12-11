import { ILogger, LogLevel } from '@microsoft/signalr';

/**
 * Writes SignalR client log messages to the browser console, prefixed with the service name.
 */
export class Logger implements ILogger {
  constructor(protected name: string) {}

  public log(logLevel: LogLevel, message: string): void {
    const text = `[${this.name}] ${message}`;
    if (logLevel >= LogLevel.Error) {
      console.error(text);
    } else if (logLevel === LogLevel.Warning) {
      console.warn(text);
    } else if (logLevel === LogLevel.Information) {
      console.info(text);
    } else {
      console.debug(text);
    }
  }
}
