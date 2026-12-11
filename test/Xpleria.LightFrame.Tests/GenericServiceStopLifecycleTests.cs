// -------------------------------------------------------------------------------
// <copyright file="GenericServiceStopLifecycleTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;
using Xunit;

/// <summary>
/// Verifies the stop notification does not signal completion before host cleanup finishes.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class GenericServiceStopLifecycleTests
{
    /// <summary>
    /// The service stop event is raised only after application shutdown has completed.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Fact]
    public async Task StopAsync_RaisesStoppedAfterApplicationShutdownCompletes()
    {
        ShutdownGateApplication.ResetShutdownGate();
        using var service = new GenericService<ShutdownGateApplication>();
        await service.StartAsync(
            ServiceInfo.Default(),
            HostingEnvironmentType.Development,
            configureServices: _ => { },
            onServiceProviderCreated: _ => { },
            cancellationToken: TestContext.Current.CancellationToken);

        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.Stopped += (_, _) => stopped.TrySetResult();
        var stopTask = service.StopAsync(TestContext.Current.CancellationToken);

        try
        {
            await ShutdownGateApplication.ShutdownStarted.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var signalBeforeShutdownCompletes = await Task.WhenAny(
                stopped.Task,
                Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken));
            Assert.NotSame(stopped.Task, signalBeforeShutdownCompletes);
        }
        finally
        {
            ShutdownGateApplication.ReleaseShutdown();
            await stopTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A probe application whose shutdown moment is held open by the test.
    /// </summary>
    public sealed class ShutdownGateApplication(IApplicationStartupConfig applicationStartupConfig)
        : BaseApplication(applicationStartupConfig, NullLogger<ShutdownGateApplication>.Instance)
    {
        private static TaskCompletionSource shutdownStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private static TaskCompletionSource shutdownRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// Gets the task that completes when application shutdown starts.
        /// </summary>
        public static Task ShutdownStarted => shutdownStarted.Task;

        /// <summary>
        /// Resets the shutdown gate for an isolated test run.
        /// </summary>
        public static void ResetShutdownGate()
        {
            shutdownStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            shutdownRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        /// <summary>
        /// Releases the blocked shutdown moment.
        /// </summary>
        public static void ReleaseShutdown() => shutdownRelease.TrySetResult();

        /// <inheritdoc/>
        protected override async Task OnShutdownAsync(CancellationToken cancellationToken = default)
        {
            shutdownStarted.TrySetResult();
            await shutdownRelease.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
