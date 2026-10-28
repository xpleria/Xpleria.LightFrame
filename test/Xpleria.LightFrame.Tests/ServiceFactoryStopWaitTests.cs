// -------------------------------------------------------------------------------
// <copyright file="ServiceFactoryStopWaitTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;
using Xunit;

/// <summary>
/// Tests that the application runner observes service stop events across initialization.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class ServiceFactoryStopWaitTests
{
    /// <summary>
    /// The runner retains a stop raised while a completed initialization wait is being returned.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task RunAsync_Completes_WhenServiceStopsDuringInitialization()
    {
        StopsDuringInitializationService.ResetDisposal();
        var runTask = ServiceFactory.RunAsync<StopsDuringInitializationService>(
            serviceInfo: new ServiceInfo("test", "test", "test"),
            singleInstanceProcess: false);
        var completion = runTask.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        await completion;
        Assert.True(completion.IsCompletedSuccessfully);
        Assert.True(StopsDuringInitializationService.IsDisposed);
    }

    /// <summary>
    /// The runner returns on a stop notification without waiting for initialization to finish.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task RunAsync_Completes_WhenStoppedBeforeInitializationCompletes()
    {
        StopsBeforeInitializationCompletesService.ResetDisposal();
        StopsBeforeInitializationCompletesService.ResetInitializationToken();
        var initialization = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        StopsBeforeInitializationCompletesService.SetInitializationCompletion(initialization);
        var runTask = ServiceFactory.RunAsync<StopsBeforeInitializationCompletesService>(
            serviceInfo: new ServiceInfo("test", "test", "test"),
            singleInstanceProcess: false);
        var completion = runTask.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        try
        {
            await completion;
            Assert.False(StopsBeforeInitializationCompletesService.IsDisposed);
            Assert.True(StopsBeforeInitializationCompletesService.InitializationTokenWasCancelled);
        }
        finally
        {
            initialization.TrySetResult();
            await runTask.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            await StopsBeforeInitializationCompletesService.DisposalCompleted.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        }

        Assert.True(completion.IsCompletedSuccessfully);
    }

    private sealed class StopsDuringInitializationService : IService, IDisposable
    {
        public static bool IsDisposed { get; private set; }

        public static void ResetDisposal() => IsDisposed = false;

        public void Dispose() => IsDisposed = true;
        /// <inheritdoc/>
        public event EventHandler<EventArgs>? Started;

        /// <inheritdoc/>
        public event EventHandler<EventArgs>? Stopped;

        /// <inheritdoc/>
        public IServiceInfo? ServiceInfo => null;

        /// <inheritdoc/>
        public Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, CancellationToken cancellationToken = default)
        {
            this.Started?.Invoke(this, EventArgs.Empty);
            return Task.FromResult(true);
        }

        /// <inheritdoc/>
        public Task<bool> StopAsync(CancellationToken cancellationToken = default)
        {
            this.Stopped?.Invoke(this, EventArgs.Empty);
            return Task.FromResult(true);
        }

        /// <inheritdoc/>
        public Task WaitForInitializationAsync(CancellationToken cancellationToken = default)
        {
            var completedInitialization = Task.CompletedTask;
            // The stop arrives after initialization is complete but before its task is returned.
            this.Stopped?.Invoke(this, EventArgs.Empty);
            return completedInitialization;
        }
    }

    /// <summary>
    /// The runner completes if the service stops before startup finishes.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task RunAsync_Completes_WhenStoppedBeforeStartupCompletes()
    {
        var previousInstance = Environment.GetEnvironmentVariable("LightFrame_Instance");
        Environment.SetEnvironmentVariable("LightFrame_Instance", "stop-test-" + Guid.NewGuid().ToString("N"));
        StopsBeforeStartupCompletesService.ResetDisposal();
        StopsBeforeStartupCompletesService.ResetStartupToken();
        var startup = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        StopsBeforeStartupCompletesService.SetStartupCompletion(startup);
        var serviceInfo = new ServiceInfo("test", "test", "test");
        var runTask = ServiceFactory.RunAsync<StopsBeforeStartupCompletesService>(
            serviceInfo: serviceInfo,
            singleInstanceProcess: true);
        var completion = runTask.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        try
        {
            await completion;
            Assert.False(StopsBeforeStartupCompletesService.IsDisposed);
            Assert.True(StopsBeforeStartupCompletesService.StartupTokenWasCancelled);
            await ServiceFactory.RunAsync<StopsBeforeStartupCompletesService>(
                serviceInfo: serviceInfo,
                singleInstanceProcess: true);
            Assert.Equal(1, StopsBeforeStartupCompletesService.StartCount);
        }
        finally
        {
            Environment.SetEnvironmentVariable("LightFrame_Instance", previousInstance);
            startup.TrySetResult(true);
            await runTask.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            await StopsBeforeStartupCompletesService.DisposalCompleted.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        }

        Assert.True(completion.IsCompletedSuccessfully);
    }

    private sealed class StopsBeforeStartupCompletesService : IService, IDisposable
    {
        private static TaskCompletionSource<bool> startupCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private static TaskCompletionSource disposedCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private static int startedCount;

        private static CancellationToken startupToken;

        /// <inheritdoc/>
        public event EventHandler<EventArgs>? Started;

        /// <inheritdoc/>
        public event EventHandler<EventArgs>? Stopped;

        /// <inheritdoc/>
        public IServiceInfo? ServiceInfo => null;

        public static bool IsDisposed { get; private set; }

        public static int StartCount => Volatile.Read(ref startedCount);

        public static Task DisposalCompleted => disposedCompletion.Task;

        public static bool StartupTokenWasCancelled => startupToken.IsCancellationRequested;

        public static void ResetStartupToken() => startupToken = default;

        public static void ResetDisposal()
        {
            IsDisposed = false;
            Interlocked.Exchange(ref startedCount, 0);
            disposedCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void Dispose()
        {
            IsDisposed = true;
            disposedCompletion.TrySetResult();
        }

        public static void SetStartupCompletion(TaskCompletionSource<bool> completion)
        {
            startupCompletion = completion;
        }



        /// <inheritdoc/>
        public Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, CancellationToken cancellationToken = default)
        {
            startupToken = cancellationToken;
            Interlocked.Increment(ref startedCount);
            this.Started?.Invoke(this, EventArgs.Empty);
            this.Stopped?.Invoke(this, EventArgs.Empty);
            return startupCompletion.Task;
        }

        /// <inheritdoc/>
        public Task<bool> StopAsync(CancellationToken cancellationToken = default)
        {
            this.Stopped?.Invoke(this, EventArgs.Empty);
            return Task.FromResult(true);
        }

        /// <inheritdoc/>
        public Task WaitForInitializationAsync(CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class StopsBeforeInitializationCompletesService : IService, IDisposable
    {
        private static TaskCompletionSource initializationCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private static TaskCompletionSource disposedCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private static CancellationToken initializationToken;

        /// <inheritdoc/>
        public event EventHandler<EventArgs>? Started;

        /// <inheritdoc/>
        public event EventHandler<EventArgs>? Stopped;

        /// <inheritdoc/>
        public IServiceInfo? ServiceInfo => null;

        public static bool IsDisposed { get; private set; }

        public static Task DisposalCompleted => disposedCompletion.Task;

        public static void ResetDisposal()
        {
            IsDisposed = false;
            disposedCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public static bool InitializationTokenWasCancelled => initializationToken.IsCancellationRequested;

        public static void ResetInitializationToken() => initializationToken = default;

        public void Dispose()
        {
            IsDisposed = true;
            disposedCompletion.TrySetResult();
        }

        public static void SetInitializationCompletion(TaskCompletionSource completion)
        {
            initializationCompletion = completion;
        }

        /// <inheritdoc/>
        public Task<bool> StartAsync(IServiceInfo serviceInfo, HostingEnvironmentType hostingEnvironmentType, Action<IServiceCollection>? configureServices = null, Action<IServiceProvider>? onServiceProviderCreated = null, CancellationToken cancellationToken = default)
        {
            this.Started?.Invoke(this, EventArgs.Empty);
            return Task.FromResult(true);
        }

        /// <inheritdoc/>
        public Task<bool> StopAsync(CancellationToken cancellationToken = default)
        {
            this.Stopped?.Invoke(this, EventArgs.Empty);
            return Task.FromResult(true);
        }

        /// <inheritdoc/>
        public Task WaitForInitializationAsync(CancellationToken cancellationToken = default)
        {
            initializationToken = cancellationToken;
            this.Stopped?.Invoke(this, EventArgs.Empty);
            return initializationCompletion.Task;
        }
    }
}
