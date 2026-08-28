// -------------------------------------------------------------------------------
// <copyright file="ServiceFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.SelfHost;

using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;

/// <summary>
/// A static class used to run the Self-Host application as a Service without Topshelf.
/// </summary>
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
        // Ensure framework constants are initialized before starting the host
        Constants.Initialize(ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs()));

        // Use the framework-level ServiceFactory (non-Topshelf) to run the SelfHost service
        LightFrame.ServiceFactory.Run<SelfHostService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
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
        Constants.Initialize(ConstantsInitializer.CreateFromArgs(Environment.GetCommandLineArgs()));

        return LightFrame.ServiceFactory.RunAsync<SelfHostService>(serviceInfo, configureServices, onServiceProviderCreated, hostingEnvironment, singleInstanceProcess);
    }
}