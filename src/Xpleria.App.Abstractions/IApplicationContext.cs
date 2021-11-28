// -------------------------------------------------------------------------------
// <copyright file="IApplicationContext.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Lamar;
    using Xpleria.App.Config;
    using Xpleria.App.Enums;

    /// <summary>
    /// The interface for getting DI instances from the IoC
    /// container of the application.
    /// </summary>
    public interface IApplicationContext
    {
        /// <summary>
        /// The event fired when the dev config has been updated.
        /// </summary>
        event EventHandler<ConfigContainterUpdatedEventArgs> DevConfigContainerUpdated;

        /// <summary>
        /// The event fired when the user config has been updated.
        /// </summary>
        event EventHandler<ConfigContainterUpdatedEventArgs> UserSettingsContainerUpdated;

        /// <summary>
        /// Gets the application IoC container.
        /// </summary>
        IContainer Container { get; }

        /// <summary>
        /// Gets the cancellation token of the application.
        /// </summary>
        CancellationToken CancellationToken { get; }

        /// <summary>
        /// Gets the dev config container.
        /// </summary>
        IConfigContainer? DevConfigContainer { get; }

        /// <summary>
        /// Gets the hosting environment of the application.
        /// </summary>
        HostingEnvironmentType HostingEnvironment { get; }

        /// <summary>
        /// Gets the user config container.
        /// </summary>
        IConfigContainer? UserSettingsContainer { get; }

        /// <summary>
        /// Gets the module for the given concrete type.
        /// </summary>
        /// <typeparam name="TConcreteType">The type of the module.</typeparam>
        /// <returns>Returns the module of the given type.</returns>
        TConcreteType? GetModule<TConcreteType>()
            where TConcreteType : class, IModule;

        /// <summary>
        /// Gets the plugin for the given concrete type.
        /// </summary>
        /// <typeparam name="TConcreteType">The type of the plugin.</typeparam>
        /// <returns>Returns the plugin of the given type.</returns>
        TConcreteType? GetPlugin<TConcreteType>()
            where TConcreteType : class, IPlugin;

        /// <summary>
        /// Gets the list of dev config schemas. The key of the dictionary is the
        /// fully qualified name of the dev config object.
        /// </summary>
        /// <returns>Returns the list of dev config schemas.</returns>
        IDictionary<string, string> GetDevConfigSchemaList();

        /// <summary>
        /// Gets the list of user config schemas. The key of the dictionary is the
        /// fully qualified name of the user config object.
        /// </summary>
        /// <returns>Returns the list of user config schemas.</returns>
        IDictionary<string, string> GetUserSettingsSchemaList();

        /// <summary>
        /// Sends a notification to be displayed on the UI.
        /// </summary>
        /// <param name="message">The notificaion message.</param>
        /// <param name="notificationType">The notification type.</param>
        void Notify(string message, NotificationType notificationType);

        /// <summary>
        /// Sends a notification to be displayed on the UI.
        /// </summary>
        /// <param name="message">The notificaion message.</param>
        /// <param name="notificationType">The notification type.</param>
        /// <param name="duration">Duration of the notification in milliseconds.</param>
        void Notify(string message, NotificationType notificationType, int duration);
    }
}
