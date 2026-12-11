// -------------------------------------------------------------------------------
// <copyright file="ServiceFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost.Topshelf;

using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.SelfHost;
using Xpleria.LightFrame.Service;

/// <summary>
/// A static class used to run the ASP .Net Core application as a Service using Topshelf.
/// </summary>
[Obsolete("Topshelf is a deprecated hosting path. The generic host replaces it: builder.Services.AddWindowsService() (or AddSystemd()) plus AddHostedService, or the ServiceFactory entry points in Xpleria.LightFrame(.SelfHost), run the same services on Microsoft.Extensions.Hosting. The package is deleted at the next major.")]
public static class ServiceFactory
{
    /// <summary>
        /// Starts the service.
        /// </summary>
        /// <param name="serviceInfo">The service information.</param>
        /// <param name="configureServices">The action that configures the services.</param>
        /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
        /// <param name="hostingEnvironment">The hosting environment of the application.</param>
        /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
        public static void RunSelfHostApplication(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        {
            LightFrame.Topshelf.ServiceFactory.Run<SelfHostService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
        }

        /// <summary>
        /// Starts the Self-Host application asynchronously and waits until it stops.
        /// </summary>
        /// <param name="serviceInfo">The service information.</param>
        /// <param name="configureServices">The action that configures the services.</param>
        /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
        /// <param name="hostingEnvironment">The hosting environment of the application.</param>
        /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
        /// <returns>A task that completes when the application stops.</returns>
        public static Task RunSelfHostApplicationAsync(IServiceInfo? serviceInfo = null, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        {
            return LightFrame.Topshelf.ServiceFactory.RunAsync<SelfHostService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
        }
    }