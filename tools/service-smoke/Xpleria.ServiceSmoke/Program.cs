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
Smoke.Mark("process exiting");

/// <summary>
/// An application that only reports its lifecycle.
/// </summary>
public sealed class SmokeApplication(IApplicationStartupConfig startupConfig, ILogger<SmokeApplication> logger)
    : BaseApplication(startupConfig, logger)
{
    /// <inheritdoc/>
    protected override Task OnInitAsync(CancellationToken cancellationToken = default)
    {
        Smoke.Mark("initialized");
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    protected override async Task OnShutdownAsync(CancellationToken cancellationToken = default)
    {
        // Long enough that a host which did not wait for shutdown would cut this short.
        await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None).ConfigureAwait(false);
        Smoke.Mark("shutdown complete");
    }
}

/// <summary>
/// Writes a lifecycle marker to the console (journald captures it under systemd) and appends it to
/// <c>smoke-markers.log</c> next to the executable (a Windows service has no console).
/// </summary>
internal static class Smoke
{
    /// <summary>Writes one <c>SMOKE:</c> marker line.</summary>
    /// <param name="step">The lifecycle step.</param>
    public static void Mark(string step)
    {
        var line = "SMOKE: " + step;
        Console.Out.WriteLine(line);
        Console.Out.Flush();
        File.AppendAllText(
            Path.Combine(AppContext.BaseDirectory, "smoke-markers.log"),
            $"{DateTimeOffset.Now:O} {line}{Environment.NewLine}");
    }
}
