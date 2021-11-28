// -------------------------------------------------------------------------------
// <copyright file="LogHub.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.SignalR.Hubs
{
    using Microsoft.AspNetCore.SignalR;
    using Microsoft.Extensions.Logging;

    /// <summary>
    /// The SignalR hub that is used by the frontend for logging.
    /// </summary>
    public class LogHub : Hub
    {
        private readonly ILogger logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="LogHub"/> class.
        /// </summary>
        /// <param name="logger">The logging service.</param>
        public LogHub(ILogger<LogHub> logger)
        {
            this.logger = logger;
        }

        /// <summary>
        /// Writes a critical log message.
        /// </summary>
        /// <param name="message">The log message.</param>
        public void LogCritical(string message)
        {
            this.logger.LogCritical(message);
        }

        /// <summary>
        /// Writes a debug log message.
        /// </summary>
        /// <param name="message">The log message.</param>
        public void LogDebug(string message)
        {
            this.logger.LogDebug(message);
        }

        /// <summary>
        /// Writes an error log message.
        /// </summary>
        /// <param name="message">The log message.</param>
        public void LogError(string message)
        {
            this.logger.LogError(message);
        }

        /// <summary>
        /// Writes an information log message.
        /// </summary>
        /// <param name="message">The log message.</param>
        public void LogInformation(string message)
        {
            this.logger.LogInformation(message);
        }

        /// <summary>
        /// Writes a trace log message.
        /// </summary>
        /// <param name="message">The log message.</param>
        public void LogTrace(string message)
        {
            this.logger.LogTrace(message);
        }

        /// <summary>
        /// Writes a warning log message.
        /// </summary>
        /// <param name="message">The log message.</param>
        public void LogWarning(string message)
        {
            this.logger.LogWarning(message);
        }
    }
}
