// -------------------------------------------------------------------------------
// <copyright file="NotificationHub.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.SignalR.Hubs
{
    using Microsoft.AspNetCore.SignalR;
    using Microsoft.Extensions.Logging;

    /// <summary>
    /// The SignalR hub that is used to send notifications to the UI.
    /// </summary>
    public class NotificationHub : Hub
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="NotificationHub"/> class.
        /// </summary>
        public NotificationHub()
        {
        }
    }
}
