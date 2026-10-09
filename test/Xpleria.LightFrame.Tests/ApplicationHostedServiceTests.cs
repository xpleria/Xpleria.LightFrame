// -------------------------------------------------------------------------------
// <copyright file="ApplicationHostedServiceTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xpleria.LightFrame.ServiceHosting;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Tests for the readiness gate: <see cref="ApplicationHostedService.StartAsync"/> is the
/// application's initialization mounted on the host, so the host cannot report started before
/// initialization completes.
/// </summary>
/// <remarks>
/// The "server-dependent module" deadlock case from the plan (5.2) is simulated with an
/// application whose <c>InitAsync</c> awaits a signal that only the running server would set:
/// the gate must stay unreported while init is blocked, and complete only once it is released.
/// This is the model-(1) readiness semantics; under model (2) the module's own
/// <c>webHostStartedTcs</c> gates readiness instead, which is not interchangeable.
/// </remarks>
public sealed class ApplicationHostedServiceTests
{
    /// <summary>
    /// Tests that the hosted-service start does not complete while the application's
    /// initialization is still blocked, and completes once it is released — readiness is
    /// deterministic, and a module waiting on the server would hold the whole host (the deadlock
    /// the plan warns about, made visible).
    /// </summary>
    [Fact]
    public async Task StartAsync_IsGatedByApplicationInitialization()
    {
        var application = new BlockingApplication();

        var services = new ServiceCollection();
        services.AddSingleton<IApplication>(application);
        services.AddHostedService<ApplicationHostedService>();

        await using var provider = services.BuildServiceProvider();
        var hostedService = provider.GetServices<IHostedService>().Single();

        var startTask = hostedService.StartAsync(TestContext.Current.CancellationToken);
        Assert.True(application.InitStarted);

        // The init gate is blocked on the "server" signal: the host must NOT report started.
        Assert.False(startTask.IsCompletedSuccessfully);
        // A TimeoutException from the bounded WaitAsync proves the gate did not complete while
        // initialization was blocked; an early completion surfaces as a thrown Assert failure.
        await Assert.ThrowsAsync<TimeoutException>(() => startTask.WaitAsync(TimeSpan.FromMilliseconds(250), TestContext.Current.CancellationToken));

        // Once the "server" releases the initialization, the gate completes.
        application.ReleaseInit();
        await startTask;

        // Stop cascades into the application's shutdown.
        await hostedService.StopAsync(TestContext.Current.CancellationToken);
        Assert.True(application.ShutdownCalled);
    }
}
