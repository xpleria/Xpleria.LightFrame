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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.DependencyInjection;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Reflection;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.ServiceHosting;

/// <summary>
/// A service class for the application with default settings. A thin adapter over the generic
/// host: one container, one <c>Build()</c>, and the application's initialization mounted as an
/// <see cref="IHostedService"/> so the host does not report started before it completes.
/// </summary>
/// <typeparam name="TApplication">The type of application.</typeparam>
public class GenericService<TApplication> : IService<TApplication>, IDisposable
    where TApplication : class, IApplication, IApplicationContext
{
    private readonly TaskCompletionSource initializationTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IServiceProvider? serviceProvider;
    private IApplicationStartupConfig? applicationStartupConfig;
    private CancellationTokenSource? cancellationTokenSource;
    private IHost? host;
    private bool hostStarted;
    private bool stoppedFired;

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
    /// Gets the generic host backing this service, once the compose moment has built it.
    /// </summary>
    /// <remarks>
    /// Named <c>ServiceHost</c>, not <c>Host</c>: a <c>Host</c> property would shadow the
    /// <c>Microsoft.Extensions.Hosting.Host</c> static class used to create the builder.
    /// </remarks>
    protected IHost? ServiceHost { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="ServiceHost"/> is already running. Set by
    /// implementations whose host starts before <see cref="StartAsync"/> (the self-host path).
    /// </summary>
    protected bool HostStarted { get; set; }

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

    /// <summary>
    /// Asynchronously starts the service and awaits until the application inside it has finished
    /// initializing, giving callers a single "fully started" await instead of having to separately
    /// call <see cref="StartAsync"/> then <see cref="WaitForInitializationAsync"/>.
    /// </summary>
    /// <param name="serviceInfo">The service information.</param>
    /// <param name="hostingEnvironmentType">The hosting environment.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <param name="onServiceProviderCreated">The delegate to be called when the application service provider is created.</param>
    /// <param name="cancellationToken">A token used to cancel waiting for start-up.</param>
    /// <returns>If the service started successfully.</returns>
    public virtual async Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, CancellationToken cancellationToken = default)
    {
        this.ServiceInfo = serviceInfo;

        // Compose moment + the hosting spine's single Build() + the load moment.
        await this.InitMethodAsync(serviceInfo, hostingEnvironmentType, configureServices, onServiceProviderCreated).ConfigureAwait(false);

        // Start moment: the host runs its hosted services; the application's initialization is
        // mounted as the readiness gate (ApplicationHostedService). RunAsync returns when the
        // host stops.
        this.StartHostOnce(cancellationToken);

        await this.WaitForInitializationAsync(cancellationToken).ConfigureAwait(false);

        foreach (var subscriber in (this.Started?.GetInvocationList() ?? []).Cast<EventHandler<EventArgs>>())
        {
            _ = Task.Run(
                () =>
                {
                    try
                    {
                        subscriber.Invoke(this, EventArgs.Empty);
                    }
                    catch (Exception e)
                    {
                        if (this.Logger.IsEnabled(LogLevel.Error))
                        {
                            this.Logger.LogError(e, "{Message}", e.Message);
                        }

                        throw;
                    }
                },
                cancellationToken);
        }

        return true;
    }

    /// <summary>
    /// Asynchronously stops the service.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>If service stopped normally.</returns>
    public virtual async Task<bool> StopAsync(CancellationToken cancellationToken = default)
    {
        if (this.cancellationTokenSource?.IsCancellationRequested == true)
        {
            return true;
        }

        try
        {
            if (this.cancellationTokenSource is not null)
            {
                await this.cancellationTokenSource.CancelAsync().ConfigureAwait(false);
            }

            if (this.host is not null)
            {
                // The host stop runs the hosted services' StopAsync in reverse registration
                // order, cascading ApplicationHostedService.StopAsync ->
                // application.ShutdownAsync.
                await this.host.StopAsync(cancellationToken).ConfigureAwait(false);
            }
            else if (this.Application is not null)
            {
                await this.Application.ShutdownAsync(cancellationToken).ConfigureAwait(false);
            }

            this.FireStoppedEvent();
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
            throw;
        }

        return true;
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
    /// The pre-<c>Build()</c> hook of the hosting spine, replacing the module-level
    /// <c>ConfigureHost(IWebHostBuilder)</c> on the modernized path: it runs with the host builder
    /// before the one and only <c>Build()</c>, when no module instance exists. Consumers opt into
    /// platform service integrations here; the spine already registers
    /// <c>AddWindowsService()</c>/<c>AddSystemd()</c> unconditionally, so console, Windows-service
    /// and systemd executions run off this one host path without branching.
    /// </summary>
    /// <remarks>
    /// This is also the host-level logging configuration point: use <c>builder.Logging</c> to add
    /// or replace providers (replacing the obsolete static <c>LightFrameLogging.Configure</c>),
    /// while levels continue to come from the configuration's <c>Logging</c> section.
    /// </remarks>
    /// <param name="builder">The host application builder.</param>
    protected virtual void ConfigureHost(IHostApplicationBuilder builder)
    {
    }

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
            this.host?.Dispose();
        }
    }

    /// <summary>
    /// Service-manager integration, unconditionally: each call is a no-op unless the process
    /// really runs under that manager (Windows SCM / systemd), so console, Windows-service and
    /// systemd runs share one host path. The packages were referenced and documented as wired
    /// since Phase 2, but neither call existed until 2026-12-04.
    /// </summary>
    /// <param name="services">The host's service collection.</param>
    private static void AddServiceManagerIntegration(IServiceCollection services)
    {
        services.AddWindowsService();
        services.AddSystemd();
    }

    /// <summary>
    /// Initializes the application: the compose moment onto the host builder's single service
    /// collection, the spine's single <c>Build()</c>, the provider binding, and the load moment.
    /// </summary>
    /// <param name="applicationStartupConfig">The startup config of the application.</param>
    /// <param name="configureServices">The action that configures the services.</param>
    /// <returns>Returns the IServiceProvider for the application.</returns>
    protected virtual async Task<IServiceProvider> InitApplicationAsync(IApplicationStartupConfig applicationStartupConfig, Action<IServiceCollection>? configureServices = null)
    {
        var builder = Host.CreateApplicationBuilder();
        AddServiceManagerIntegration(builder.Services);

        // LightFrame logging owns the providers, as it did before the spine; the host's default
        // console provider is cleared so the compose below re-adds exactly the old set.
        builder.Logging.ClearProviders();

        // ONE configuration: LightFrame's BuildConfiguration (command line — including the
        // --instance/--constants switch mappings —, environment, appsettings) is chained into the
        // host builder's configuration, appended last so it wins for the keys it defines. Paths,
        // the compose below, the component-config pass and everything the host resolves
        // afterwards all read this one chain; nothing builds a second source of truth for paths.
        // (Host.CreateApplicationBuilder() with no args adds no command-line provider of its
        // own — chaining LightFrame's is what carries --instance/--config-root through.)
        var applicationConfiguration = DefaultConfiguration.BuildConfiguration();
        builder.Configuration.AddConfiguration(applicationConfiguration);

        // Logging levels are configuration-driven — the "Logging" section in appsettings.json or
        // LightFrame_-prefixed environment variables — because the host builder already registers
        // AddConfiguration(builder.Configuration.GetSection("Logging")) for its own logging, and
        // the chain above feeds that section. Phase 6's change is the removal of every
        // Trace-everything default filter, which is what used to override those rules; do NOT add
        // a second AddConfiguration here (measured: the spine test passes with and without it, so
        // a duplicate would only be a false claim of ownership).

        // Compose moment: base services (paths, application, scanner, logging) first, then the
        // caller's registrations — all on the host's one service collection.
        this.ConfigureBaseServices(builder.Services, applicationConfiguration);
        configureServices?.Invoke(builder.Services);

        ConfigureComponentConfigs(builder, applicationConfiguration);

        // The init gate is registered last, so consumer hosted services (registered above via
        // configureServices) start before the application's initialization, by registration order.
        builder.Services.AddHostedService<ApplicationHostedService>();

        // Pre-Build() hook: runs with the builder, before the one and only Build().
        this.ConfigureHost(builder);

        var builtHost = builder.Build();
        this.host = builtHost;
        this.serviceProvider = builtHost.Services;

        this.Application = builtHost.Services.GetRequiredService<TApplication>();
        if (this.Application is BaseApplication baseApplication)
        {
            baseApplication.BindServiceProvider(builtHost.Services);
        }

        // The host fires ApplicationStopped when the host (and with it the application) is shut
        // down; surface it as the service's Stopped event so waiters observe the stop.
        builtHost.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopped.Register(this.OnHostApplicationStopped);

        // Load moment, after Build() and before start: the application scans its elements and
        // walks their LoadAsync (single-flight — modules also self-load inside InitAsync, so both
        // orders are safe and nothing loads twice).
        await this.Application.LoadAsync(this.applicationStartupConfig?.CancellationToken ?? CancellationToken.None).ConfigureAwait(false);

        return this.serviceProvider;
    }

    private static void ConfigureComponentConfigs(HostApplicationBuilder builder, IConfiguration applicationConfiguration)
    {
        // The scan registered the IComponentConfig instances; ensure and repair their files,
        // add them to the host configuration, and bind their settings before the single Build().
        // With no component configs registered this is a no-op; the legacy store remains supported.
        ComponentConfigBinder.ConfigureComponentConfigs(
            builder.Configuration,
            builder.Services,
            new LightFramePaths(applicationConfiguration).ConfigFolderPath,
            LogFactory.GetLogger("Xpleria.LightFrame.Configuration.ComponentConfigBinder"));
    }

    /// <summary>
    /// Add the application, modules &amp; plugins and logging to the service collection, building the
    /// application configuration with <see cref="DefaultConfiguration.BuildConfiguration"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    protected void ConfigureBaseServices(IServiceCollection services)
    {
        // Build configuration using the centralized method with switch mappings for
        // --instance/-i and --constants/-c.
        var configuration = DefaultConfiguration.BuildConfiguration();
        this.ConfigureBaseServices(services, configuration);
    }

    /// <summary>
    /// Add the application, modules &amp; plugins and logging to the service collection using a
    /// pre-built configuration, so callers that already built one avoid building it twice.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The pre-built application configuration.</param>
    protected void ConfigureBaseServices(IServiceCollection services, IConfiguration configuration)
    {
        try
        {
            if (this.applicationStartupConfig is not null)
            {
                services.AddSingleton(this.applicationStartupConfig);
            }

            // Register paths first so the scanner and the services resolve them from the seam.
            DefaultConfiguration.AddLightFramePaths(services, configuration);

            // A dedicated paths instance (rather than resolving from the provider) keeps the
            // scanner free of BuildServiceProvider.
            var paths = new LightFramePaths(configuration);

            services.ConfigureApplication<TApplication>();
            DefaultConfiguration.AddConsoleHelp(services);
            DefaultConfiguration.AddModulesAndPlugins(services, DefaultAssemblySource.Instance, paths);
            this.AddLogging(services);
        }
        catch (Exception e)
        {
            this.Logger.LogError("Startup failed due to an exception.");
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "{Message}", e.Message);
            }

            if (e is ReflectionTypeLoadException loadExcption)
            {
                #pragma warning disable S3267 // This loop logs each loader exception; it does not filter, select, or aggregate items.
                foreach (var loaderException in loadExcption.LoaderExceptions ?? [])
                {
                    if (this.Logger.IsEnabled(LogLevel.Error))
                    {
                        this.Logger.LogError(loaderException, "{Message}", loaderException?.Message ?? "Unknown loader exception.");
                    }
                }
                #pragma warning restore S3267
            }

            this.Logger.LogError("Press any key to exit...");
            WaitForAKeyIfInteractive();
            throw;
        }
    }

    /// <summary>
    /// Waits for a key when the process has an interactive console; a blocking
    /// <see cref="Console.ReadKey()"/> under a Windows service, a container or redirected streams
    /// would hang (or throw) — and must never replace the exception it is reporting.
    /// </summary>
    private static void WaitForAKeyIfInteractive()
    {
        if (!Environment.UserInteractive || Console.IsOutputRedirected)
        {
            return;
        }

        try
        {
            Console.ReadKey();
        }
        catch (InvalidOperationException)
        {
            // Input is redirected too; the console wait is best-effort.
        }
    }

    private async Task InitMethodAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironment, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null)
    {
        ThreadPool.GetMinThreads(out var minWorker, out var minIOC);

        if (ThreadPool.SetMinThreads(25, minIOC) && this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace("\n\nChanged minimum worker threads from {MinWorker} to 25\n", minWorker);
        }

        this.cancellationTokenSource = new CancellationTokenSource();
        this.applicationStartupConfig = new ApplicationStartupConfig(hostingEnvironment, serviceInfo, this.cancellationTokenSource.Token);

        try
        {
            this.serviceProvider = await this.InitApplicationAsync(this.applicationStartupConfig, configureServices).ConfigureAwait(false);

            onServiceProviderCreated?.Invoke(this.serviceProvider);
        }
        catch (Exception e)
        {
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "{Message}", e.Message);
            }

            this.initializationTcs.TrySetException(e);
            throw;
        }
        finally
        {
            this.initializationTcs.TrySetResult();
        }
    }

    private void StartHostOnce(CancellationToken cancellationToken)
    {
        if (this.host is null || this.hostStarted)
        {
            return;
        }

        this.hostStarted = true;
        var hostRunTask = this.host.RunAsync(cancellationToken);

        // Observe host failures so an init-gate failure does not surface as an unobserved task
        // exception; the failure is already propagated through the initialization wait.
        _ = hostRunTask.ContinueWith(
            t => this.Logger.LogError(t.Exception, "{Message}", t.Exception?.Message ?? "The application host failed."),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    private void OnHostApplicationStopped()
    {
        this.cancellationTokenSource?.Cancel();
        this.FireStoppedEvent();
    }

    private void FireStoppedEvent()
    {
        if (this.stoppedFired)
        {
            return;
        }

        this.stoppedFired = true;
        foreach (var subscriber in (this.Stopped?.GetInvocationList() ?? []).Cast<EventHandler<EventArgs>>())
        {
            _ = Task.Run(
                () =>
                {
                    try
                    {
                        subscriber.Invoke(this, EventArgs.Empty);
                    }
                    catch (Exception e)
                    {
                        if (this.Logger.IsEnabled(LogLevel.Error))
                        {
                            this.Logger.LogError(e, "{Message}", e.Message);
                        }

                        throw;
                    }
                }, CancellationToken.None);
        }
    }
}
