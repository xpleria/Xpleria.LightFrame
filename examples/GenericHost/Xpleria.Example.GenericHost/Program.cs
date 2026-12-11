// Entry point. ServiceFactory.RunConsoleApplicationAsync builds ONE Microsoft.Extensions.Hosting
// host for the application, scans this assembly for modules, components and component configs,
// and returns when the host stops (Ctrl+C, a service stop, or the --run-for timer below).
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xpleria.Example.GenericHost;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Logging.Serilog;

// --run-for=<seconds> is an example-only switch: it stops the host after that many seconds, so a
// run can be checked from a script. Without it the application runs until Ctrl+C.
int? runForSeconds = args.Select(ParseRunFor).FirstOrDefault(seconds => seconds.HasValue);

// Serilog reads its sinks and levels from the "Serilog" section of appsettings.json, which is
// copied next to the executable.
var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

await ServiceFactory.RunConsoleApplicationAsync(configureServices: services =>
{
    // Serilog replaces the default console provider. It is registered on the host's single
    // service collection, before the host is built.
    services.AddLogging(logging => logging.ClearProviders().AddLightFrameSerilog(configuration));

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
