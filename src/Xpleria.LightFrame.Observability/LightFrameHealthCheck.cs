// -------------------------------------------------------------------------------
// <copyright file="LightFrameHealthCheck.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Observability;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

/// <summary>
/// Reports the framework's own health rather than process liveness: the loaded modules and plugins
/// of the running application, read through <see cref="IApplicationContext"/>.
/// </summary>
/// <remarks>
/// <para>
/// The read path is the container: modules and plugins are registered services (the scan registers
/// them and <c>IApplicationContext.GetModule&lt;T&gt;</c> resolves them the same way), so
/// <c>ServiceProvider.GetServices&lt;IModule&gt;()</c> is the only enumeration surface that exists
/// without an Abstractions contract change. Components are <b>not</b> reported: they are per-module
/// typed lists (<c>BaseModule&lt;TComponent&gt;.GetLoadedComponents()</c>) with no generic
/// enumeration surface, so including them would mean a breaking Abstractions addition.
/// </para>
/// <para>
/// Which status maps to what: a module that has not completed its load step is
/// <see cref="HealthStatus.Unhealthy"/> — the framework is not functional. A plugin that is
/// disabled is <see cref="HealthStatus.Degraded"/> — the framework is up and an owner is
/// deliberately off. Otherwise <see cref="HealthStatus.Healthy"/>. The counts and the names of the
/// pending/disabled elements travel in <see cref="HealthReportEntry.Data"/>.
/// </para>
/// </remarks>
public sealed class LightFrameHealthCheck : IHealthCheck
{
    private readonly IApplicationContext applicationContext;
    private readonly ILogger<LightFrameHealthCheck>? logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="LightFrameHealthCheck"/> class.
    /// </summary>
    /// <param name="applicationContext">The application context whose service provider holds the
    /// registered modules and plugins.</param>
    /// <param name="logger">An optional logger, used to record a non-healthy result once.</param>
    public LightFrameHealthCheck(IApplicationContext applicationContext, ILogger<LightFrameHealthCheck>? logger = null)
    {
        this.applicationContext = applicationContext;
        this.logger = logger;
    }

    /// <inheritdoc/>
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<HealthCheckResult>(cancellationToken);
        }

        var modules = this.applicationContext.ServiceProvider.GetServices<IModule>().ToList();
        var plugins = this.applicationContext.ServiceProvider.GetServices<IPlugin>().ToList();

        var pending = modules.Where(static module => !module.IsLoaded).Select(static module => module.Name).ToList();
        var disabled = plugins.Where(static plugin => !plugin.IsEnabled).Select(static plugin => plugin.Name).ToList();

        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["instance"] = this.applicationContext.Instance,
            ["environment"] = this.applicationContext.HostingEnvironment.ToString(),
            ["modules.total"] = modules.Count,
            ["modules.loaded"] = modules.Count - pending.Count,
            ["plugins.total"] = plugins.Count,
            ["plugins.enabled"] = plugins.Count - disabled.Count,
        };

        if (pending.Count > 0)
        {
            data["modules.pending"] = pending;
            this.logger?.LogWarning("Health check: {PendingCount} module(s) have not completed their load step: {PendingModules}", pending.Count, pending);
            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"{pending.Count} of {modules.Count} module(s) have not completed their load step.",
                data: data));
        }

        if (disabled.Count > 0)
        {
            data["plugins.disabled"] = disabled;
            this.logger?.LogDebug("Health check: {DisabledCount} plugin(s) are disabled: {DisabledPlugins}", disabled.Count, disabled);
            return Task.FromResult(HealthCheckResult.Degraded(
                $"{disabled.Count} of {plugins.Count} plugin(s) are disabled.",
                data: data));
        }

        return Task.FromResult(HealthCheckResult.Healthy(
            $"{modules.Count} module(s) and {plugins.Count} plugin(s) are loaded.",
            data));
    }
}
