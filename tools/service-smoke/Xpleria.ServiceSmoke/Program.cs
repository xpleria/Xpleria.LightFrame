// Smoke harness for running a LightFrame application as an OS service (systemd or a Windows
// service). It uses the normal entry point, ServiceFactory.Run with GenericService, which hosts the
// application on the Generic Host with AddSystemd()/AddWindowsService() always registered. It
// writes one marker line at each lifecycle step, so a service manager's log shows that startup
// and graceful shutdown both ran. See tools/service-smoke/README.md.
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Service;

// Not RunApplication<T>: its new() constraint rejects any application with a DI constructor,
// which is every BaseApplication subclass (recorded in the Stage 1-3 implementation notes).
ServiceFactory.Run<GenericService<SmokeApplication>>(singleInstanceProcess: false);
Console.Out.WriteLine("SMOKE: process exiting");
Console.Out.Flush();

/// <summary>
/// An application that only reports its lifecycle.
/// </summary>
public sealed class SmokeApplication(IApplicationStartupConfig startupConfig, ILogger<SmokeApplication> logger)
    : BaseApplication(startupConfig, logger)
{
    /// <inheritdoc/>
    protected override Task OnInitAsync(CancellationToken cancellationToken = default)
    {
        Console.Out.WriteLine("SMOKE: initialized");
        Console.Out.Flush();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    protected override async Task OnShutdownAsync(CancellationToken cancellationToken = default)
    {
        // Long enough that a host which did not wait for shutdown would cut this short.
        await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(false);
        Console.Out.WriteLine("SMOKE: shutdown complete");
        Console.Out.Flush();
    }
}
