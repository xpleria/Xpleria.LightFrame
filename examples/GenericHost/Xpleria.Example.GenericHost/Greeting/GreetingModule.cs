namespace Xpleria.Example.GenericHost.Greeting;

using Microsoft.Extensions.Logging;
using Xpleria.LightFrame;

// A module groups components and plugins. The framework discovers it by its IModule implementation
// and runs its init after the host has started (the host reports started only when init is done).
public sealed class GreetingModule(IServiceProvider applicationServiceProvider, ILogger<GreetingModule> logger)
    : ConsoleModule<IComponent, IPlugin>("Greeting Module", applicationServiceProvider, logger)
{
    protected override Task OnInitAsync(CancellationToken cancellationToken)
    {
        this.Logger.LogInformation("Module initialized: {Module}", this.Name);
        return Task.CompletedTask;
    }

    // Called on host stop, after the components have been shut down.
    protected override Task OnShutdownAsync(CancellationToken cancellationToken)
    {
        this.Logger.LogInformation("Module shut down: {Module}", this.Name);
        return Task.CompletedTask;
    }
}
