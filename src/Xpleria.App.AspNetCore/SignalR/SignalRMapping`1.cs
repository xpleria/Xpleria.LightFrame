// -------------------------------------------------------------------------------
// <copyright file="SignalRMapping`1.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.SignalR
{
    using System;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Http.Connections;
    using Microsoft.AspNetCore.Routing;
    using Microsoft.AspNetCore.SignalR;

    /// <summary>
    /// The class that holds the SignalR mapping information.
    /// </summary>
    /// <typeparam name="THub">The <see cref="Hub"/> type to be mapped.</typeparam>
    public class SignalRMapping<THub> : ISignalRMapping
        where THub : Hub
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SignalRMapping{THub}"/> class.
        /// </summary>
        /// <param name="path">The path to which the <see cref="Hub"/> is mapped.</param>
        /// <param name="configureOptions">The configuration options.</param>
        public SignalRMapping(string path, Action<HttpConnectionDispatcherOptions> configureOptions)
        {
            this.Path = path;
            this.ConfigureOptions = configureOptions;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="SignalRMapping{THub}"/> class.
        /// </summary>
        /// <param name="path">The path to which the <see cref="Hub"/> is mapped.</param>
        public SignalRMapping(string path)
        {
            this.Path = path;
        }

        /// <summary>
        /// Gets or sets the path to which the <see cref="Hub"/> is mapped.
        /// </summary>
        protected string Path { get; set; }

        /// <summary>
        /// Gets or sets the configuration options.
        /// </summary>
        protected Action<HttpConnectionDispatcherOptions>? ConfigureOptions { get; set; }

        /// <inheritdoc/>
        public void Map(IEndpointRouteBuilder endpoints)
        {
            if (endpoints is null)
            {
                throw new ArgumentNullException(nameof(endpoints), "Parameter endpoints is null.");
            }

            if (this.ConfigureOptions != null)
            {
                endpoints.MapHub<THub>(this.Path, this.ConfigureOptions);
            }
            else
            {
                endpoints.MapHub<THub>(this.Path);
            }
        }
    }
}
