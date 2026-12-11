// -------------------------------------------------------------------------------
// <copyright file="DiagnosticsEmissionTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Mono.Options;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Configuration.Diagnostics;
using Xpleria.LightFrame.Diagnostics;
using Xpleria.LightFrame.Logging;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Phase 6 Part B: the framework's telemetry actually fires. The names are pinned elsewhere; this
/// pins the emissions — that a module's load step produces the hosting span and both hosting
/// instruments, so a consumer's wildcard registration has something to receive.
/// </summary>
/// <remarks>
/// In the build-configuration collection on purpose: a tracer provider and a meter listener are
/// process-wide by construction (they see every activity and measurement on the sources they
/// enable, whoever raises it), and the spine tests in that collection load modules too. Running
/// concurrently with them would make these assertions depend on another test's timing.
/// </remarks>
[Collection(BuildConfigurationCollection.Name)]
public sealed class DiagnosticsEmissionTests
{
    /// <summary>
    /// The load moment is observable: the module's load step runs <b>inside</b> a
    /// <c>module.load</c> span tagged with the module, and both hosting instruments are sampled.
    /// The span is observed from inside the load step rather than looked up in the collector,
    /// because the collector also sees every other activity raised on the framework's sources.
    /// </summary>
    [Fact]
    public async Task ModuleLoad_EmitsTheHostingSpanAndBothInstruments()
    {
        var collector = new ActivityCollector();
        using var tracerProvider = Sdk.CreateTracerProviderBuilder()
            .AddSource(LightFrameDiagnostics.SourcePrefix + "*")
            .AddProcessor(collector)
            .Build();

        var counterMeasurements = new List<(string Instrument, long Value)>();
        var histogramInstruments = new List<string>();
        using var meterListener = new MeterListener
        {
            InstrumentPublished = static (instrument, listener) =>
            {
                if (instrument.Meter.Name.StartsWith(LightFrameDiagnostics.SourcePrefix, StringComparison.Ordinal))
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, value, _, _) => counterMeasurements.Add((instrument.Name, value)));
        meterListener.SetMeasurementEventCallback<double>((instrument, _, _, _) => histogramInstruments.Add(instrument.Name));
        meterListener.Start();

        var application = new LoadProbeApplication(new ProbeStartupConfig());
        var module = new SpanProbeModule();

        await application.LoadModuleAsync(module, TestContext.Current.CancellationToken).ConfigureAwait(true);

        var span = Assert.IsType<Activity>(module.SpanDuringLoad);
        Assert.Equal("module.load", span.DisplayName);
        Assert.Equal(module.Name, span.GetTagItem("lf.module.name"));
        Assert.Equal(module.GetType().FullName, span.GetTagItem("lf.module.type"));

        // Integer comparison: the counter is a Counter<long>, and comparing a float to an exact
        // value is what S1244 forbids. The histogram's value is not asserted — its presence is.
        Assert.Contains(counterMeasurements, measurement =>
            string.Equals(measurement.Instrument, LightFrameDiagnostics.ModulesLoadedInstrument, StringComparison.Ordinal) && measurement.Value == 1);
        Assert.Contains(histogramInstruments, instrument =>
            string.Equals(instrument, LightFrameDiagnostics.ModuleLoadDurationInstrument, StringComparison.Ordinal));
    }

    /// <summary>
    /// The configuration compose pass is observable too: one <c>component-configs.compose</c> span
    /// on the configuration subsystem's source, tagged with the descriptor count, plus a sample on
    /// its counter. The configuration package is standalone, so this also pins that its literally
    /// spelled source name is what a wildcard registration receives.
    /// </summary>
    [Fact]
    public void ComponentConfigPass_EmitsTheConfigurationSpanAndCounter()
    {
        var root = Path.Combine(Path.GetTempPath(), "lf-compose-emission-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var collector = new ActivityCollector();
            using var tracerProvider = Sdk.CreateTracerProviderBuilder()
                .AddSource(LightFrameDiagnostics.SourcePrefix + "*")
                .AddProcessor(collector)
                .Build();

            var counterMeasurements = new List<(string Instrument, long Value)>();
            using var meterListener = new MeterListener
            {
                InstrumentPublished = static (instrument, listener) =>
                {
                    if (instrument.Meter.Name.StartsWith(LightFrameDiagnostics.SourcePrefix, StringComparison.Ordinal))
                    {
                        listener.EnableMeasurementEvents(instrument);
                    }
                },
            };
            meterListener.SetMeasurementEventCallback<long>((instrument, value, _, _) => counterMeasurements.Add((instrument.Name, value)));
            meterListener.Start();

            var configuration = new Microsoft.Extensions.Configuration.ConfigurationManager
            {
                ["config-root"] = root,
            };
            var services = new ServiceCollection();
            services.AddSingleton<IComponentConfig>(new ProbeComponentConfig());
            services.AddLogging();

            ComponentConfigBinder.ConfigureComponentConfigs(configuration, services, root);

            var span = Assert.Single(collector.Snapshot, candidate => string.Equals(candidate.DisplayName, "component-configs.compose", StringComparison.Ordinal));
            Assert.Equal(1, span.GetTagItem("lf.component-configs.count"));
            Assert.Contains(counterMeasurements, measurement =>
                string.Equals(measurement.Instrument, LightFrameConfigurationDiagnostics.ComponentConfigsBoundInstrument, StringComparison.Ordinal)
                && measurement.Value == 1);
        }
        finally
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
                // A config file may still be held open; leak the tree.
            }
        }
    }

    /// <summary>
    /// The first bootstrap logger creation raises its activity inside the factory. A collectible
    /// load context gives the once-only static factory fresh state without adding a production reset hook.
    /// </summary>
    [Fact]
    public void BootstrapLoggerCreation_EmitsTheFactoryActivity()
    {
        var loadContext = new SharedDependencyLoadContext();
        ActivitySource? source = null;

        try
        {
            var coreAssembly = loadContext.LoadFromAssemblyPath(typeof(LogFactory).Assembly.Location);
            var diagnosticsType = coreAssembly.GetType("Xpleria.LightFrame.Diagnostics.LightFrameDiagnostics", throwOnError: true)!;
            source = Assert.IsType<ActivitySource>(diagnosticsType.GetProperty("Logging", BindingFlags.Public | BindingFlags.Static)!.GetValue(null));
            var activities = new ConcurrentQueue<Activity>();
            using var listener = new ActivityListener
            {
                ShouldListenTo = candidate => ReferenceEquals(candidate, source),
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity => activities.Enqueue(activity),
            };
            ActivitySource.AddActivityListener(listener);

            var logFactoryType = coreAssembly.GetType("Xpleria.LightFrame.Logging.LogFactory", throwOnError: true)!;
            var getLogger = logFactoryType.GetMethod(
                "GetLogger",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(string) },
                modifiers: null)!;
            _ = getLogger.Invoke(null, new object[] { "contract.bootstrap" });

            var activity = Assert.Single(activities);
            Assert.Equal("logging.bootstrap-factory", activity.DisplayName);
            Assert.Same(source, activity.Source);
        }
        finally
        {
            source?.Dispose();
            loadContext.Unload();
        }
    }

    private sealed class SharedDependencyLoadContext : AssemblyLoadContext
    {
        public SharedDependencyLoadContext()
            : base("LightFrame.LogFactory.Probe", isCollectible: true)
        {
        }

        protected override System.Reflection.Assembly? Load(AssemblyName assemblyName)
        {
            return AssemblyLoadContext.Default.LoadFromAssemblyName(assemblyName);
        }
    }

    /// <summary>
    /// Colours the spans it is handed, so a test can assert on what a consumer's registration would
    /// have received.
    /// </summary>
    private sealed class ActivityCollector : BaseProcessor<Activity>
    {
        private readonly List<Activity> spans = [];
        // net8.0 has no System.Threading.Lock, which MA0158 and Sonar S9422 would otherwise demand.
#pragma warning disable MA0158, S9422
        private readonly object gate = new();
#pragma warning restore MA0158, S9422

        /// <summary>
        /// Gets the spans seen so far. A snapshot, because a span can end on any thread — including
        /// one belonging to another test whose activity this provider also samples.
        /// </summary>
        public IReadOnlyList<Activity> Snapshot
        {
            get
            {
                lock (this.gate)
                {
                    return this.spans.ToArray();
                }
            }
        }

        public override void OnEnd(Activity data)
        {
            lock (this.gate)
            {
                this.spans.Add(data);
            }
        }
    }

    /// <summary>
    /// A module that records the ambient activity while its load step runs, which is the only way to
    /// assert what the load moment's span covers without consulting a process-wide collector. The
    /// constructor parameter is optional for the usual reason: the assembly scan registers every
    /// <see cref="IModule"/> and the type must stay activatable by the container.
    /// </summary>
    private sealed class SpanProbeModule(string name = "SpanProbeModule") : IModule
    {
        public Activity? SpanDuringLoad { get; private set; }

        public OptionSet CommandLineOptions { get; } = new();

        public ComponentType ComponentType => ComponentType.Module;

        public IElementConfig ElementConfig { get; } = new ComponentConfig<EmptyJsonConfig, EmptyJsonConfig>();

        public string? Icon => null;

        public string Name { get; } = name;

        public bool IsLoaded => true;

        public Task InitAsync(CancellationToken cancellationToken = default)
        {
            this.SpanDuringLoad = Activity.Current;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    /// <summary>
    /// The smallest <see cref="IApplicationStartupConfig"/> the load moment needs.
    /// </summary>
    private sealed class ProbeStartupConfig : IApplicationStartupConfig
    {
        public CancellationToken CancellationToken => CancellationToken.None;

        public HostingEnvironmentType HostingEnvironment => HostingEnvironmentType.Development;

        public IServiceInfo ServiceInfo { get; set; } = Xpleria.LightFrame.Service.ServiceInfo.Default();
    }

    /// <summary>
    /// An application whose single module load step can be driven directly: <c>InitModuleAsync</c>
    /// is protected, and the web/self-host entry points would drag a whole host into the test.
    /// </summary>
    private sealed class LoadProbeApplication(IApplicationStartupConfig applicationStartupConfig)
        : BaseApplication(applicationStartupConfig, NullLogger<LoadProbeApplication>.Instance)
    {
        public Task LoadModuleAsync(IModule module, CancellationToken cancellationToken = default)
            => this.InitModuleAsync(module, cancellationToken);
    }
}
