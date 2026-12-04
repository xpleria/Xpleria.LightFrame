namespace Xpleria.Example.GenericHost.Greeting;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xpleria.LightFrame;

// A component is the unit of work a module owns. The framework scans it into the host container,
// so its constructor receives host services directly. Here that is IOptions<GreetingSettings>.
public sealed class GreetingComponent(
    IServiceProvider applicationServiceProvider,
    ILogger<GreetingComponent> logger,
    IOptions<GreetingSettings> settings) : ConsoleComponent("Greeting Component", applicationServiceProvider, logger)
{
    protected override Task OnInitAsync(CancellationToken cancellationToken)
    {
        // The value comes from the settings file, after the host has bound it.
        var value = settings.Value;
        this.Logger.LogInformation("Settings read: Message='{Message}', Repeat={Repeat}", value.Message, value.Repeat);

        for (var line = 1; line <= value.Repeat; line++)
        {
            this.Logger.LogInformation("{Message} ({Line}/{Repeat})", value.Message, line, value.Repeat);
        }

        return Task.CompletedTask;
    }

    protected override Task OnShutdownAsync(CancellationToken cancellationToken)
    {
        this.Logger.LogInformation("Component shut down: {Component}", this.Name);
        return Task.CompletedTask;
    }
}
