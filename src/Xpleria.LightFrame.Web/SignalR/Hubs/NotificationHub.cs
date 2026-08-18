// -------------------------------------------------------------------------------
// <copyright file="NotificationHub.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.SignalR.Hubs;

using Microsoft.AspNetCore.SignalR;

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