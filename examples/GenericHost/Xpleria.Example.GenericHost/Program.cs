// Entry point. ServiceFactory.RunConsoleApplicationAsync builds ONE Microsoft.Extensions.Hosting
// host for the application, scans this assembly for modules, components and component configs,
// and returns when the host stops (Ctrl+C, a service stop, or the --run-for timer below).
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xpleria.Example.GenericHost;
using Xpleria.LightFrame;

// --run-for=<seconds> is an example-only switch: it stops the host after that many seconds, so a
// run can be checked from a script. Without it the application runs until Ctrl+C.
int? runForSeconds = args.Select(ParseRunFor).FirstOrDefault(seconds => seconds.HasValue);

await ServiceFactory.RunConsoleApplicationAsync(configureServices: services =>
{
    // Consumer registrations go on the host's single service collection. This runs before the
    // host is built, so a hosted service added here starts before the application initializes.
    if (runForSeconds is int seconds)
    {
        services.AddHostedService(provider => new StopAfterHostedService(
            provider.GetRequiredService<IHostApplicationLifetime>(), seconds));
    }
});

static int? ParseRunFor(string argument)
{
    const string prefix = "--run-for=";
    return argument.StartsWith(prefix, StringComparison.Ordinal)
        && int.TryParse(argument.AsSpan(prefix.Length), out var seconds)
        && seconds > 0
            ? seconds
            : null;
}
