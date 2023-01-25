// -------------------------------------------------------------------------------
// <copyright file="GenericService`1.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App
{
    using System;
    using System.IO;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using Lamar;
    using Microsoft.Extensions.DependencyInjection;
    using Newtonsoft.Json;
    using NLog;
    using Xpleria.App.Config;
    using Xpleria.App.DependencyInjection;
    using Xpleria.App.Enums;
    using Xpleria.App.Logging;
    using Xpleria.App.Service;

    /// <summary>
    /// A service class for the application with default settings.
    /// </summary>
    /// <typeparam name="TApplication">The type of application.</typeparam>
    public class GenericService<TApplication> : IService<TApplication>, IDisposable
        where TApplication : class, IApplication, IApplicationContext
    {
        private readonly ManualResetEvent initializationEvent = new (false);
        private readonly LogFactory logFactory;
        private IContainer? container;
        private IApplicationStartupConfig? applicationStartupConfig;
        private CancellationTokenSource? cancellationTokenSource;

        /// <summary>
        /// Initializes a new instance of the <see cref="GenericService{TApplication}"/> class.
        /// </summary>
        public GenericService()
        {
            this.logFactory = NLogConfig.CreateDefault();
            this.Logger = this.logFactory.GetCurrentClassLogger();
        }

        /// <inheritdoc/>
        public event EventHandler<EventArgs>? Started;

        /// <inheritdoc/>
        public event EventHandler<EventArgs>? Stopped;

        /// <inheritdoc/>
        public TApplication? Application { get; set; }

        /// <summary>
        /// Gets the logging service.
        /// </summary>
        protected Logger Logger { get; }

        /// <inheritdoc/>
        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <inheritdoc/>
        public bool OnStart(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironment, Action<IContainer>? onContainerCreate = null)
        {
            Task.Run(() => this.InitMethod(serviceInfo, hostingEnvironment, onContainerCreate));

            foreach (EventHandler<EventArgs> subscriber in this.Started?.GetInvocationList() ?? Array.Empty<Delegate>())
            {
                Task.Run(() =>
                {
                    try
                    {
                        subscriber.Invoke(this, EventArgs.Empty);
                    }
                    catch (Exception e)
                    {
                        this.Logger.Error(e, e.Message);
                        throw;
                    }
                });
            }

            return true;
        }

        /// <summary>
        /// The stop method of the service.
        /// </summary>
        /// <returns>If service stopped normally.</returns>
        public bool OnStop()
        {
            try
            {
                this.cancellationTokenSource?.Cancel();
                foreach (EventHandler<EventArgs> subscriber in this.Stopped?.GetInvocationList() ?? Array.Empty<Delegate>())
                {
                    Task.Run(() =>
                    {
                        try
                        {
                            subscriber.Invoke(this, EventArgs.Empty);
                        }
                        catch (Exception e)
                        {
                            this.Logger.Error(e, e.Message);
                            throw;
                        }
                    });
                }

                Task.Run(() => LogManager.Shutdown());
            }
            catch (Exception e)
            {
                Console.WriteLine(e.Message);
                throw;
            }

            return true;
        }

        /// <inheritdoc/>
        public void WaitForInitialization()
        {
            this.initializationEvent.WaitOne();
            this.Application?.WaitForInitialization();
        }

        /// <summary>
        /// Adds logging dependancy.
        /// </summary>
        /// <param name="services">The service registry of the container.</param>
        protected virtual void AddLogging(ServiceRegistry services) => DefaultConfiguration.AddLogging(services);

        /// <summary>
        /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        /// <param name="disposing">Whether the object is being disposed.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.logFactory?.Dispose();
                this.container?.Dispose();
                this.cancellationTokenSource?.Dispose();
            }
        }

        /// <summary>
        /// Initializes the application.
        /// </summary>
        /// <param name="applicationStartupConfig">The startup config of the application.</param>
        /// <returns>Returns the IoC container for the application.</returns>
        protected virtual IContainer InitApplication(IApplicationStartupConfig applicationStartupConfig)
        {
            var container = new Container(services => this.ConfigureBaseServices(services));
            this.Application = container.GetInstance<TApplication>();
            this.Application.Init();
            return container;
        }

        /// <summary>
        /// Add the application, modules &amp; plugins, Lamar and logging to the IoC container.
        /// </summary>
        /// <param name="services">The service registry.</param>
        protected void ConfigureBaseServices(ServiceRegistry services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            try
            {
                if (this.applicationStartupConfig is not null)
                {
                    services.AddSingleton(this.applicationStartupConfig);
                }

                DefaultConfiguration.AddApplication<TApplication>(services);
                DefaultConfiguration.AddLamar(services);
                DefaultConfiguration.AddModulesAndPlugins(services);
                this.AddLogging(services);
            }
            catch (Exception e)
            {
                this.Logger.Error("Startup failed due to an exception.");
                this.Logger.Error(e, e.Message);

                if (e is ReflectionTypeLoadException loadExcption)
                {
                    foreach (var loaderException in loadExcption.LoaderExceptions ?? Array.Empty<Exception>())
                    {
                        this.Logger.Error(loaderException, loaderException?.Message ?? "Unknown loader exception.");
                    }
                }

                this.Logger.Error("Press any key to exit...");
                Console.ReadKey();
                throw;
            }
        }

        private void InitMethod(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironment, Action<IContainer>? onContainerCreate = null)
        {
            ThreadPool.GetMinThreads(out var minWorker, out var minIOC);

            if (ThreadPool.SetMinThreads(25, minIOC))
            {
                this.Logger.Trace("\n\nChanged minimum worker threads from {0} to 25\n", minWorker);
            }

            this.cancellationTokenSource = new CancellationTokenSource();
            this.applicationStartupConfig = new ApplicationStartupConfig(hostingEnvironment, serviceInfo, this.cancellationTokenSource.Token);

            try
            {
                this.container = this.InitApplication(this.applicationStartupConfig);
                if (this.container is null)
                {
                    throw new ApplicationException($"Null container was returned. Could not start application");
                }

                onContainerCreate?.Invoke(this.container);
            }
            catch (Exception e)
            {
                this.Logger.Error(e, e.Message);
                throw;
            }
            finally
            {
                this.initializationEvent.Set();
            }
        }
    }
}
