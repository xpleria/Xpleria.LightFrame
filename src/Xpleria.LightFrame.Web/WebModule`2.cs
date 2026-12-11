// -------------------------------------------------------------------------------
// <copyright file="WebModule`2.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Web.DependencyInjection;
using Xpleria.LightFrame.Web.Diagnostics;
using Xpleria.LightFrame.Web.Extensions;
using Xpleria.LightFrame.Web.Hosting;
using Xpleria.LightFrame.Web.Settings;
using WebApp = Microsoft.AspNetCore.Builder.WebApplication;

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TComponent">The interface to be implemented by the module's components.</typeparam>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
public abstract class WebModule<TComponent, TPlugin> : BaseModule<TComponent, TPlugin>, IWebModule
    where TComponent : class, IComponent
    where TPlugin : IPlugin
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WebModule{TComponent, TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    protected WebModule(string moduleName, IServiceProvider applicationServiceProvider, ILogger<WebModule<TComponent, TPlugin>> logger)
        : base(moduleName, applicationServiceProvider, logger)
    {
        if (string.IsNullOrEmpty(moduleName))
        {
            throw new ArgumentException("Module name cannot be null or empty.", nameof(moduleName));
        }

        this.WebSettings = new WebSettings(this.GetType().Assembly, this.GetType().Namespace + ".WebRoot");
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WebModule{TComponent, TPlugin}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationServiceProvider">The application's IServiceProvider.</param>
    protected WebModule(string moduleName, string moduleWebPath, IServiceProvider applicationServiceProvider, ILogger<WebModule<TComponent, TPlugin>> logger)
        : base(moduleName, applicationServiceProvider, logger)
    {
        if (string.IsNullOrEmpty(moduleName))
        {
            throw new ArgumentException("Module name cannot be null or empty.", nameof(moduleName));
        }

        this.WebSettings = new WebSettings
        {
            WebPath = moduleWebPath,
            WebRootNamespace = this.GetType().Namespace + ".WebRoot",
        };
    }

    /// <inheritdoc/>
    public IWebSettings WebSettings { get; set; }

    /// <inheritdoc/>
    protected override void AddLogging(IServiceCollection services) => DefaultWebConfiguration.AddLogging(services);

    /// <summary>
    /// Configures the ASP .NET Core app. The single pipeline-moment composition point: the loaded
    /// modules'/plugins' declarations (the load moment) are applied to the built
    /// <see cref="WebApplication"/>. Mappings are static; <b>availability is dynamic</b> - every
    /// mapped endpoint is tagged with its owner and the <see cref="WebOwnerGateMiddleware"/>
    /// (immediately after routing) answers 404 for a disabled owner, so
    /// <c>DisableAsync</c>/<c>EnableAsync</c> never remap the pipeline.
    /// </summary>
    /// <param name="app">The web application built by the host, after the load moment completes.</param>
    protected void ConfigureAppInternal(WebApp app)
    {
        using var activity = LightFrameWebDiagnostics.Web.StartActivity("web.pipeline.configure");
        activity?.SetTag("lf.module.name", this.Name);

        this.ServiceProvider = app.Services;

        if (this.WebSettings.CorsPolicy != null)
        {
            app.UseCors(this.WebSettings.CorsPolicy.Name);
        }

        app.UseRouting();

        // The owner gate sits immediately after UseRouting, before the static mounts and the
        // endpoint mapping, so a disabled owner's assets and routes all answer 404.
        app.UseMiddleware<WebOwnerGateMiddleware>();

        // Deterministic order (sorted by full type name): directory enumeration order is not
        // guaranteed, so the same plugin set must produce the same pipeline on any machine.
        var webPlugins = this.LoadedPluginsList.OfType<IWebPlugin>()
            .OrderBy(static plugin => plugin.GetType().FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var registry = app.Services.GetRequiredService<WebOwnerRegistry>();
        var moduleOwnerName = this.GetType().FullName ?? this.Name;

        this.RegisterWebOwnersAndStaticFiles(app, registry, webPlugins, moduleOwnerName);
        this.MapWebEndpoints(app, webPlugins, moduleOwnerName);

        LightFrameWebDiagnostics.PipelinesConfigured.Add(1);
        this.Configure(app);
    }

    private void RegisterWebOwnersAndStaticFiles(WebApp app, WebOwnerRegistry registry, List<IWebPlugin> webPlugins, string moduleOwnerName)
    {
        registry.Add(moduleOwnerName, this.WebSettings.GetBaseHref(), () => true);
        foreach (var plugin in webPlugins)
        {
            // The plugin's IsEnabled is the live availability probe: IPlugin.DisableAsync /
            // EnableAsync flip it, and the gate reads it per request - mappings never change.
            var pluginOwnerName = plugin.GetType().FullName ?? plugin.Name;
            registry.Add(pluginOwnerName, plugin.WebSettings.GetBaseHref(), () => plugin.IsEnabled);

            if (plugin.WebSettings.WebRootAssembly != null && !string.IsNullOrWhiteSpace(plugin.WebSettings.WebRootNamespace?.Trim()))
            {
                app.UseStaticFiles(new StaticFileOptions()
                {
                    FileProvider = new EmbeddedFileProvider(plugin.WebSettings.WebRootAssembly, plugin.WebSettings.WebRootNamespace),
                    RequestPath = plugin.WebSettings.GetBaseHref(),
                });
            }
        }

        var webRootDirectory = Path.Combine(AppContext.BaseDirectory, "WebRoot");
        if (Directory.Exists(webRootDirectory))
        {
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(webRootDirectory),
                RequestPath = string.Empty,
            });
        }
    }

    private void MapWebEndpoints(WebApp app, List<IWebPlugin> webPlugins, string moduleOwnerName)
    {
        // Endpoint mapping at the top level (the retired UseEndpoints block, re-typed): MVC
        // conventional routes, per-plugin SPA index + mappings, then the module's own.
        app.MapControllers();

        foreach (var plugin in webPlugins)
        {
            var pluginOwnerName = plugin.GetType().FullName ?? plugin.Name;

            if (plugin.WebSettings.ConfigureSpaIndex)
            {
                TaggedMapGet(app, plugin.WebSettings.GetBaseHref(), pluginOwnerName, context => context.ReturnIndexFile(plugin.WebSettings.WebRootAssembly, plugin.WebSettings.WebRootNamespace));
            }

            foreach (var signalRMapping in plugin.WebSettings.GetSignalRMappings())
            {
                TaggedMap(signalRMapping.Map(app), pluginOwnerName);
            }

            foreach (var mvcRouteMapping in plugin.WebSettings.GetMvcRouteMappings())
            {
                TaggedMap(mvcRouteMapping.Map(app), pluginOwnerName);
            }
        }

        foreach (var signalRMapping in this.WebSettings.GetSignalRMappings())
        {
            TaggedMap(signalRMapping.Map(app), moduleOwnerName);
        }

        foreach (var mvcRouteMapping in this.WebSettings.GetMvcRouteMappings())
        {
            TaggedMap(mvcRouteMapping.Map(app), moduleOwnerName);
        }

        if (this.WebSettings.ConfigureSpaIndex)
        {
            TaggedMapGet(app, this.WebSettings.GetBaseHref(), moduleOwnerName, context => context.ReturnIndexFile(this.WebSettings.WebRootAssembly, this.WebSettings.WebRootNamespace));
            app.MapFallback(async context => await context.ReturnIndexFile(this.WebSettings.WebRootAssembly, this.WebSettings.WebRootNamespace).ConfigureAwait(false));
        }
    }

    /// <summary>
    /// Maps the SPA index endpoint, tagged with its owner for the gate.
    /// </summary>
    private static void TaggedMapGet(WebApp app, string pattern, string ownerName, Func<HttpContext, Task> handler)
    {
        app.MapGet(pattern, handler).Add(endpointBuilder => endpointBuilder.Metadata.Add(new WebOwnerMetadata(ownerName)));
    }

    /// <summary>
    /// Tags a mapped route with its owner for the gate. The mapping's own convention builder may
    /// be <see langword="null"/> when the mapping produced no conventionable endpoints.
    /// </summary>
    private static void TaggedMap(IEndpointConventionBuilder? mapping, string ownerName)
    {
        mapping?.Add(endpointBuilder => endpointBuilder.Metadata.Add(new WebOwnerMetadata(ownerName)));
    }

    /// <summary>
    /// Configures the service collection.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected void ConfigureServicesInternal(IServiceCollection services)
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Configuring service collection for Module: {Module}", this.Name);
        }

        var mvcBuilder = services.AddControllersWithViews();
        mvcBuilder.AddApplicationPart(this.WebSettings.WebRootAssembly);

        services.AddRouting();
        services.AddSingleton<WebOwnerRegistry>();

        this.ConfigureBaseServices(services);

        if (this.WebSettings.CorsPolicy != null)
        {
            services.AddCors(options => options.AddPolicy(this.WebSettings.CorsPolicy.Name, this.WebSettings.CorsPolicy.PolicyBuilder));
        }

        DefaultWebConfiguration.ConfigureWebServices(services, this.WebSettings.WebRootAssembly, this.ApplicationContext.HostingEnvironment == HostingEnvironmentType.Development);

        this.ConfigureServices(services);
    }

    /// <summary>
    /// Override this method to configure the ASP .Net Core app. Only for modules using Web Host.
    /// </summary>
    /// <param name="app">The application builder object that is used to configure the application's request pipeline.</param>
    protected virtual void Configure(IApplicationBuilder app)
    {
    }

    /// <inheritdoc/>
    protected override void ConfigurePlugin(IServiceCollection services, TPlugin plugin)
    {
        if (plugin is IWebPlugin webPlugin)
        {
            webPlugin.WebSettings.ModuleWebPath = this.WebSettings.WebPath;
            if (webPlugin.WebSettings.WebRootAssembly is not null)
            {
                services.AddControllersWithViews().AddApplicationPart(webPlugin.WebSettings.WebRootAssembly);
            }
        }
    }

    /// <inheritdoc/>
    protected override void ConfigureModule()
    {
        this.ConfigureSettings(this.WebSettings);
    }

    /// <summary>
    /// Override this method to configure the ASP .Net Core settings of the module.
    /// </summary>
    /// <param name="webSettings">The ASP .Net Core settings of the module.</param>
    protected virtual void ConfigureSettings(IWebSettings webSettings)
    {
    }

    /// <inheritdoc/>
    protected override IEnumerable<TPlugin> IsPluginConflicted(TPlugin plugin)
    {
        return plugin is not IWebPlugin webPlugin || string.IsNullOrEmpty(webPlugin.WebSettings.WebPath) ? [] : this.LoadedPluginsList.OfType<IWebPlugin>().Where(p =>
        {
            var conflicted = p.WebSettings.WebPath.Equals(webPlugin.WebSettings.WebPath, StringComparison.InvariantCulture);
            if (conflicted && this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError("Could load '{PluginFullName}'. The Web Path for the plugin is conflicting with '{ConflictingPluginFullName}'.", plugin.GetType().FullName, p.GetType().FullName);
            }

            return conflicted;
        }).OfType<TPlugin>();
    }
}
