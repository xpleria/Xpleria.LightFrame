// -------------------------------------------------------------------------------
// <copyright file="LightFrameConfigurationDiagnostics.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration.Diagnostics;

using System.Diagnostics;
using System.Diagnostics.Metrics;

/// <summary>
/// The configuration subsystem's <see cref="ActivitySource"/> and <see cref="Meter"/>.
/// </summary>
/// <remarks>
/// This package deliberately references no other LightFrame package (it is usable standalone), so
/// it cannot share <c>Xpleria.LightFrame.Diagnostics.LightFrameDiagnostics.SourcePrefix</c>. The
/// name is spelled out instead; the name <b>is</b> the contract a registration matches, so it must
/// stay <c>Xpleria.LightFrame.Configuration</c> for a <c>Xpleria.LightFrame.*</c> wildcard
/// registration to pick it up.
/// </remarks>
public static class LightFrameConfigurationDiagnostics
{
    /// <summary>
    /// The instrument reporting how many component configs the compose pass bound.
    /// </summary>
    public const string ComponentConfigsBoundInstrument = "lf.component-configs.bound";

    /// <summary>
    /// The version reported for the source and the meter: this assembly's version.
    /// </summary>
    private static readonly string SourceVersion = typeof(LightFrameConfigurationDiagnostics).Assembly.GetName().Version?.ToString() ?? "0.0.0";

    /// <summary>
    /// Gets the activity source of the configuration subsystem. Activities raised here:
    /// <c>component-configs.compose</c> (the host-tier compose pass).
    /// </summary>
    public static ActivitySource Configuration { get; } = new("Xpleria.LightFrame.Configuration", SourceVersion);

    /// <summary>
    /// Gets the meter of the configuration subsystem, carrying
    /// <see cref="ComponentConfigsBoundInstrument"/>.
    /// </summary>
    public static Meter ConfigurationMeter { get; } = new("Xpleria.LightFrame.Configuration", SourceVersion);

    /// <summary>
    /// Gets the counter incremented once per component config bound by the compose pass.
    /// </summary>
    public static Counter<long> ComponentConfigsBound { get; } = ConfigurationMeter.CreateCounter<long>(ComponentConfigsBoundInstrument, "configs", "Component configs bound to options by the compose pass.");
}
