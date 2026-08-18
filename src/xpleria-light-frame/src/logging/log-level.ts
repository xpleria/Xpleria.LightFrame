/* eslint-disable no-unused-vars */
/* eslint-disable no-shadow */
export enum LogLevel {

  /** Log level for very low severity diagnostic messages. */
  Trace = 'Trace',

  /** Log level for low severity diagnostic messages. */
  Debug = 'Debug',

  /** Log level for informational diagnostic messages. */
  Information = 'Information',

  /** Log level for diagnostic messages that indicate a non-fatal problem. */
  Warning = 'Warning',

  /** Log level for diagnostic messages that indicate a failure in the current operation. */
  Error = 'Error',

  /** Log level for diagnostic messages that indicate a failure that will terminate the entire application. */
  Critical = 'Critical'
}
