// -------------------------------------------------------------------------------
// <copyright file="LightFrameWebDiagnostics.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.Diagnostics;

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Xpleria.LightFrame.Diagnostics;

/// <summary>
/// The web subsystem's <see cref="ActivitySource"/> and <see cref="Meter"/>. They live in this
/// package rather than in the core because only this package raises them, but they share the
/// framework's name prefix (<see cref="LightFrameDiagnostics.SourcePrefix"/>) so one wildcard
/// registration covers every subsystem.
/// </summary>
public static class LightFrameWebDiagnostics
{
    /// <summary>
    /// The instrument reporting how many web pipelines the framework configured.
    /// </summary>
    public const string PipelinesConfiguredInstrument = "lf.web.pipelines.configured";

    /// <summary>
    /// The version reported for the source and the meter: this assembly's version.
    /// </summary>
    private static readonly string SourceVersion = typeof(LightFrameWebDiagnostics).Assembly.GetName().Version?.ToString() ?? "0.0.0";

    /// <summary>
    /// Gets the activity source of the web subsystem. Activities raised here:
    /// <c>web.pipeline.configure</c> (the single pipeline-moment composition point).
    /// </summary>
    public static ActivitySource Web { get; } = new(LightFrameDiagnostics.SourcePrefix + "Web", SourceVersion);

    /// <summary>
    /// Gets the meter of the web subsystem, carrying <see cref="PipelinesConfiguredInstrument"/>.
    /// </summary>
    public static Meter WebMeter { get; } = new(LightFrameDiagnostics.SourcePrefix + "Web", SourceVersion);

    /// <summary>
    /// Gets the counter incremented once per web pipeline the framework configured.
    /// </summary>
    public static Counter<long> PipelinesConfigured { get; } = WebMeter.CreateCounter<long>(PipelinesConfiguredInstrument, "pipelines", "Web pipelines configured by the framework.");
}
