// -------------------------------------------------------------------------------
// <copyright file="GenericService`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Service;

/// <summary>
/// A service class for the application with default settings.
/// </summary>
/// <typeparam name="TApplication">The type of application.</typeparam>
public class GenericService<TApplication> : IService<TApplication>, IDisposable
    where TApplication : class, IApplication, IApplicationContext
{
    private readonly TaskCompletionSource initializationTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IServiceProvider? serviceProvider;
    private IApplicationStartupConfig? applicationStartupConfig;
    private CancellationTokenSource? cancellationTokenSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="GenericService{TApplication}"/> class.
    /// </summary>
    public GenericService()
    {
        this.Logger = LogFactory.GetLogger<GenericService<TApplication>>();
    }

    /// <inheritdoc/>
    public event EventHandler<EventArgs>? Started;

    /// <inheritdoc/>
    public event EventHandler<EventArgs>? Stopped;

    /// <inheritdoc/>
    public TApplication? Application { get; set; }

    /// <inheritdoc/>
    public IServiceInfo? ServiceInfo { get; protected set; }

    /// <summary>
    /// Gets the logging service.
    /// </summary>
    protected ILogger Logger { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public bool Start(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironment, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null)
    {
        this.ServiceInfo = serviceInfo;

        Task.Run(() => this.InitMethod(serviceInfo, hostingEnvironment, configureServices, onServiceProviderCreated));

        foreach (var subscriber in (this.Started?.GetInvocationList() ?? []).Cast<EventHandler<EventArgs>>())
        {
            Task.Run(() =>
            {
                try
                {
                    subscriber.Invoke(this, EventArgs.Empty);
                }
                catch (Exception e)
                {
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(e, "{message}", e.Message);
                    }

                    throw;
                }
            });
        }

        return true;
    }

    /// <summary>
    /// Asynchronously starts the service and awaits until the application inside it has finished
    /// initializing, giving callers a single "fully started" await instead of having to separately
    /// call <see cref="Start"/> then <see cref="WaitForInitialization"/>.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="hostingEnvironment">The hosting environment.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application container is created.</param>
    /// <param name="cancellationToken">A token used to cancel waiting for start-up.</param>
    /// <returns>If the service started successfully.</returns>
    public virtual async Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironment, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, CancellationToken cancellationToken = default)
    {
        var started = this.Start(serviceInfo, hostingEnvironment, configureServices, onServiceProviderCreated);

        await this.WaitForInitializationAsync(cancellationToken).ConfigureAwait(false);

        return started;
    }

    /// <summary>
    /// The stop method of the service.
    /// </summary>
    /// <returns>If service stopped normally.</returns>
    public bool Stop()
    {
        try
        {
            this.cancellationTokenSource?.Cancel();
            foreach (var subscriber in (this.Stopped?.GetInvocationList() ?? []).Cast<EventHandler<EventArgs>>())
            {
                Task.Run(() =>
                {
                    try
                    {
                        subscriber.Invoke(this, EventArgs.Empty);
                    }
                    catch (Exception e)
                    {
                        if (this.Logger.IsEnabled(LogLevel.Error))
                        {
                            this.Logger.LogError(e, "{message}", e.Message);
                        }

                        throw;
                    }
                });
            }
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
            throw;
        }

        return true;
    }

    /// <summary>
    /// Asynchronously stops the service.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>If service stopped normally.</returns>
    public virtual Task<bool> StopAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(this.Stop, cancellationToken);
    }

    /// <inheritdoc/>
    public void WaitForInitialization()
    {
        this.initializationTcs.Task.GetAwaiter().GetResult();
        this.Application?.WaitForInitialization();
    }

    /// <summary>
    /// Asynchronously waits until the service - and the application running inside it - have finished initializing.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel waiting. It does not cancel initialization itself.</param>
    /// <returns>A task that completes once initialization has finished.</returns>
    public async Task WaitForInitializationAsync(CancellationToken cancellationToken = default)
    {
        await this.initializationTcs.Task.WaitAsync(cancellationToken).ConfigureAwait(false);

        if (this.Application is not null)
        {
            await this.Application.WaitForInitializationAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Adds logging dependency.
    /// </summary>
    /// <param name="services">The service collection.</param>
    protected virtual void AddLogging(IServiceCollection services) => DefaultConfiguration.AddLogging(services);

    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    /// <param name="disposing">Whether the object is being disposed.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (this.serviceProvider is IDisposable disposable)
            {
                disposable.Dispose();
            }

            this.cancellationTokenSource?.Dispose();
        }
    }

    /// <summary>
    /// Initializes the application.
    /// </summary>
    /// <param name="applicationStartupConfig">The startup config of the application.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <returns>Returns the IServiceProvider for the application.</returns>
    protected virtual IServiceProvider InitApplication(IApplicationStartupConfig applicationStartupConfig, Action<IServiceCollection>? configureServices = null)
    {
        var services = new ServiceCollection();

        ConfigureServices(services);

        var provider = services.BuildServiceProvider();
        this.Application = provider.GetRequiredService<TApplication>();
        this.Application.Init();
        return provider;

        void ConfigureServices(IServiceCollection services)
        {
            this.ConfigureBaseServices(services);
            configureServices?.Invoke(services);
        }
    }

    /// <summary>
    /// Add the application, modules &amp; plugins and logging to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    protected void ConfigureBaseServices(IServiceCollection services)
    {
        try
        {
            if (this.applicationStartupConfig is not null)
            {
                services.AddSingleton(this.applicationStartupConfig);
            }

            DefaultConfiguration.AddApplication<TApplication>(services);
            DefaultConfiguration.AddConsoleHelp(services);
            DefaultConfiguration.AddModulesAndPlugins(services);
            this.AddLogging(services);
        }
        catch (Exception e)
        {
            this.Logger.LogError("Startup failed due to an exception.");
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "{message}", e.Message);
            }

            if (e is ReflectionTypeLoadException loadExcption)
            {
                foreach (var loaderException in loadExcption.LoaderExceptions ?? [])
                {
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(loaderException, "{message}", loaderException?.Message ?? "Unknown loader exception.");
                    }
                }
            }

            this.Logger.LogError("Press any key to exit...");
            Console.ReadKey();
            throw;
        }
    }

    private void InitMethod(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironment, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null)
    {
        ThreadPool.GetMinThreads(out var minWorker, out var minIOC);

        if (ThreadPool.SetMinThreads(25, minIOC))
        {
            if (this.Logger.IsEnabled(LogLevel.Trace))
            {
                this.Logger.LogTrace("\n\nChanged minimum worker threads from {minWorker} to 25\n", minWorker);
            }
        }

        this.cancellationTokenSource = new CancellationTokenSource();
        this.applicationStartupConfig = new ApplicationStartupConfig(hostingEnvironment, serviceInfo, this.cancellationTokenSource.Token);

        try
        {
            this.serviceProvider = this.InitApplication(this.applicationStartupConfig, configureServices);

            onServiceProviderCreated?.Invoke(this.serviceProvider);
        }
        catch (Exception e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "{message}", e.Message);
            }

            this.initializationTcs.TrySetException(e);
            throw;
        }
        finally
        {
            this.initializationTcs.TrySetResult();
        }
    }
}
