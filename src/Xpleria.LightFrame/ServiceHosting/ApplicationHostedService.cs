// -------------------------------------------------------------------------------
// <copyright file="ApplicationHostedService.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.ServiceHosting;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

/// <summary>
/// The <see cref="IHostedService"/> adapter that makes the application's initialization the
/// host's readiness gate: the host does not report started until <c>InitAsync</c> completes.
/// </summary>
/// <remarks>
/// <c>IHostedService.StartAsync</c>, not <see cref="Microsoft.Extensions.Hosting.BackgroundService"/>.
/// <c>BackgroundService.ExecuteAsync</c> runs fire-and-forget and would let the host report ready
/// before initialization completed. The host awaits <see cref="StartAsync"/> before it reports
/// started, so returning from it means the application is genuinely initialized.
///
/// <para>Deadlock discipline: because <c>StartAsync</c> is awaited before the web server starts,
/// anything here that waits for the server deadlocks the host. Work that must happen after the
/// server is listening belongs in a hosted service registered <em>after</em> this one (the spine
/// registers it last, so registration order is the ordering contract), never inside the init gate.
/// </para>
/// </remarks>
/// <param name="application">The application whose lifecycle this adapter mounts onto the host.</param>
public sealed class ApplicationHostedService(IApplication application) : IHostedService
{
    private readonly IApplication application = application;

    /// <summary>
    /// The start moment: initializes the application. The host awaits this before it reports
    /// started — readiness is deterministic.
    /// </summary>
    /// <param name="cancellationToken">A token that signals host stop has been requested.</param>
    /// <returns>A task that completes once application initialization has finished.</returns>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        return this.application.InitAsync(cancellationToken);
    }

    /// <summary>
    /// The stop moment: shuts the application down in an orderly fashion.
    /// </summary>
    /// <param name="cancellationToken">A token bounding how long shutdown is allowed to take.</param>
    /// <returns>A task that completes once the application has shut down.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        return this.application.ShutdownAsync(cancellationToken);
    }
}
