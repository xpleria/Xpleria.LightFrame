// -------------------------------------------------------------------------------
// <copyright file="LightFrameDiagnostics.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Diagnostics;

using System.Diagnostics;
using System.Diagnostics.Metrics;

/// <summary>
/// The framework's <see cref="ActivitySource"/>s and <see cref="Meter"/>s, one per subsystem, all
/// named under <see cref="SourcePrefix"/>. Observability consumers opt in by name — the wildcard
/// form (<c>SourcePrefix + "*"</c>) covers every subsystem at once — so no framework code needs to
/// know an exporter exists. With no listener attached <see cref="ActivitySource.StartActivity(string, ActivityKind)"/>
/// returns <see langword="null"/> and the call costs effectively nothing.
/// </summary>
/// <remarks>
/// The framework carries no OpenTelemetry dependency: <see cref="ActivitySource"/> and
/// <see cref="Meter"/> are BCL types. There is no reflection here, so no
/// <c>RequiresUnreferencedCode</c> annotation is warranted; the real trimming hazard is different —
/// a registration matches sources by <b>name</b>, which the linker cannot see, so a trimmed
/// consumer must keep the sources it wants alive. <c>Xpleria.LightFrame.Observability</c> touches
/// these members statically for exactly that reason.
/// </remarks>
public static class LightFrameDiagnostics
{
    /// <summary>
    /// The prefix every framework source and meter name starts with. The registration wildcard a
    /// consumer uses is <c>SourcePrefix + "*"</c>.
    /// </summary>
    public const string SourcePrefix = "Xpleria.LightFrame.";

    /// <summary>
    /// The instrument reporting how many modules reached loaded state.
    /// </summary>
    public const string ModulesLoadedInstrument = "lf.modules.loaded";

    /// <summary>
    /// The instrument reporting how long one module's load step took, in milliseconds.
    /// </summary>
    public const string ModuleLoadDurationInstrument = "lf.module.load.duration";

    /// <summary>
    /// The version reported for every source and meter: the core assembly's version.
    /// </summary>
    private static readonly string SourceVersion = typeof(LightFrameDiagnostics).Assembly.GetName().Version?.ToString() ?? "0.0.0";

    /// <summary>
    /// Gets the activity source of the hosting subsystem — the application and module lifecycle.
    /// Activities raised here: <c>module.load</c> (one per module load step).
    /// </summary>
    public static ActivitySource Hosting { get; } = new(SourcePrefix + "Hosting", SourceVersion);

    /// <summary>
    /// Gets the activity source of the logging subsystem. Activities raised here:
    /// <c>logging.bootstrap-factory</c> (the pre-provider bootstrap factory build).
    /// </summary>
    public static ActivitySource Logging { get; } = new(SourcePrefix + "Logging", SourceVersion);

    /// <summary>
    /// Gets the meter of the hosting subsystem, carrying <see cref="ModulesLoadedInstrument"/> and
    /// <see cref="ModuleLoadDurationInstrument"/>.
    /// </summary>
    public static Meter HostingMeter { get; } = new(SourcePrefix + "Hosting", SourceVersion);

    /// <summary>
    /// Gets the counter incremented once per module that reaches loaded state.
    /// </summary>
    public static Counter<long> ModulesLoaded { get; } = HostingMeter.CreateCounter<long>(ModulesLoadedInstrument, "modules", "Modules that reached loaded state.");

    /// <summary>
    /// Gets the histogram of module load-step durations, in milliseconds.
    /// </summary>
    public static Histogram<double> ModuleLoadDuration { get; } = HostingMeter.CreateHistogram<double>(ModuleLoadDurationInstrument, "ms", "Duration of one module's load step.");

}
