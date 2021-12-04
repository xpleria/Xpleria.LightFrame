namespace Xpleria.App;

using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Lamar;
using Topshelf;
using Topshelf.Runtime.DotNetCore;
using Xpleria.App.Enums;
using Xpleria.App.Logging;
using Xpleria.App.Reflection;
using Xpleria.App.Service;

/// <summary>
/// A static class used to run an application as a Service using Topshelf.
/// </summary>
public class ServiceFactory
{
    /// <summary>
    /// Starts the service. This call is blocking.
    /// </summary>
    /// <typeparam name="TService">The type of the service.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void Run<TService>(IServiceInfo? serviceInfo = null, Action<IContainer>? onContainerCreate = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TService : class, IService, new()
    {
        NLogConfig.CreateDefault(hostingEnvironment == HostingEnvironmentType.Development);

        AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(AssemblyResolver.ComponentResolver);

        var logger = NLog.LogManager.GetLogger(typeof(ServiceFactory).FullName);

        if (singleInstanceProcess && Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName).Length > 1)
        {
            logger.Error("Instance already running! Cannot start Application");
            logger.Error("Press any key to exit...");
            Console.ReadKey();
            return;
        }

        serviceInfo ??= ServiceInfo.Default();

        try
        {
            HostFactory.Run(configure =>
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) || RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                {
                    configure.UseEnvironmentBuilder(target => new DotNetCoreEnvironmentBuilder(target));
                }

                configure.Service<TService>(s =>
                {
                    s.ConstructUsing(() => new TService());
                    s.WhenStarted((service) => service.OnStart(serviceInfo, hostingEnvironment, onContainerCreate));
                    s.WhenStopped((service) => service.OnStop());
                });

                configure.SetDescription(serviceInfo.Description);
                configure.SetDisplayName(serviceInfo.DisplayName);
                configure.SetServiceName(serviceInfo.Name);
            });
        }
        catch (Exception e)
        {
            logger.Error(e.Message);
            throw;
        }
    }

    /// <summary>
    /// Starts the service. This call is blocking.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    /// <typeparam name="TApplicationDevConfig">The type of the service.</typeparam>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void Run<TApplication, TApplicationDevConfig>(IServiceInfo? serviceInfo = null, Action<IContainer>? onContainerCreate = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
        where TApplication : BaseApplication, new()
    {
        Run<GenericService<TApplication>>(serviceInfo, onContainerCreate, hostingEnvironment, singleInstanceProcess);
    }

    /// <summary>
    /// Starts the service.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="onContainerCreate">The delegate to be called when the application container is created.</param>
    /// <param name="hostingEnvironment">The hosting environment of the application.</param>
    /// <param name="singleInstanceProcess">Whether only a single instance of the process should exist.</param>
    public static void RunConsoleApplication(IServiceInfo? serviceInfo = null, Action<IContainer>? onContainerCreate = null, HostingEnvironmentType hostingEnvironment = HostingEnvironmentType.Production, bool singleInstanceProcess = true)
    {
        Run<ApplicationService>(serviceInfo, onContainerCreate, hostingEnvironment, singleInstanceProcess);
    }
}
