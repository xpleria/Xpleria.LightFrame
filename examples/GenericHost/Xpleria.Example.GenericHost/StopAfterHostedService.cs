namespace Xpleria.Example.GenericHost;

using Microsoft.Extensions.Hosting;

// Stops the host after a fixed delay. It only exists for the --run-for switch. It calls the same
// StopApplication() that Ctrl+C triggers, so the shutdown path it exercises is the real one:
// the host stops ApplicationHostedService, which runs the application's ShutdownAsync.
public sealed class StopAfterHostedService(IHostApplicationLifetime lifetime, int seconds) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(seconds), stoppingToken);
        Console.WriteLine($"--run-for: {seconds}s elapsed, stopping the host.");
        lifetime.StopApplication();
    }
}
