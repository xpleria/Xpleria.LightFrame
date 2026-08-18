// -------------------------------------------------------------------------------
// <copyright file="WebModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lamar;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.Web.DependencyInjection;
using Xpleria.LightFrame.Web.Settings;
using Xpleria.LightFrame.SeflHost.Extensions;

/// <summary>
/// The abstract class for an application module.
/// </summary>
/// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
public abstract class WebModule<TPlugin> : BaseModule<TPlugin>, IWebModule
    where TPlugin : IPlugin
{
    /// <summary>
    /// Initializes a new instance of the <see cref="WebModule{TPluginType}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationContainer">The application's IoC Container.</param>
    public WebModule(string moduleName, IContainer applicationContainer, ILogger<WebModule<TPlugin>> logger)
        : base(moduleName, applicationContainer, logger)
    {
        if (string.IsNullOrEmpty(moduleName))
        {
            throw new ArgumentException("Module name cannot be null or empty.", nameof(moduleName));
        }

        if (applicationContainer is null)
        {
            throw new ArgumentNullException(nameof(applicationContainer));
        }

        this.WebSettings = new WebSettings(this.GetType().Assembly, this.GetType().Namespace + ".WebRoot");
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WebModule{TPluginType}"/> class.
    /// </summary>
    /// <param name="moduleName">The name of the module.</param>
    /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
    /// <param name="logger">The logging service.</param>
    /// <param name="applicationContainer">The application's IoC Container.</param>
    public WebModule(string moduleName, string moduleWebPath, IContainer applicationContainer, ILogger<WebModule<TPlugin>> logger)
        : base(moduleName, applicationContainer, logger)
    {
        if (string.IsNullOrEmpty(moduleName))
        {
            throw new ArgumentException("Module name cannot be null or empty.", nameof(moduleName));
        }

        if (applicationContainer is null)
        {
            throw new ArgumentNullException(nameof(applicationContainer));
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
    public override void Init()
    {
        this.ConfigureSettings(this.WebSettings);
    }

    /// <inheritdoc/>
    protected override void AddLogging(ServiceRegistry services) => DefaultWebConfiguration.AddLogging(services);

    /// <summary>
    /// Configures the ASP .NET Core app.
    /// </summary>
    /// <param name="app">The application builder object that is used to configure the application's request pipeline.</param>
    protected void ConfigureAppInternal(IApplicationBuilder app)
    {
        if (app is null)
        {
            throw new ArgumentNullException(nameof(app));
        }

        this.Container = app.ApplicationServices.GetService<IContainer>();

        if (this.WebSettings.CorsPolicy != null)
        {
            app.UseCors(this.WebSettings.CorsPolicy.Name);
        }

        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions()
        {
            FileProvider = new EmbeddedFileProvider(this.WebSettings.WebRootAssembly, this.WebSettings.WebRootNamespace),
            RequestPath = this.WebSettings.GetBaseHref(),
        });

        foreach (var plugin in this.LoadedPluginsList.OfType<IWebPlugin>())
        {
            if (plugin.WebSettings.WebRootAssembly != null && !string.IsNullOrWhiteSpace(plugin.WebSettings.WebRootNamespace?.Trim()))
            {
                app.UseStaticFiles(new StaticFileOptions()
                {
                    FileProvider = new EmbeddedFileProvider(plugin.WebSettings.WebRootAssembly, plugin.WebSettings.WebRootNamespace),
                    RequestPath = plugin.WebSettings.GetBaseHref(),
                });
            }
        }

        var webRootRirectory = Path.Combine(Constants.BaseDirectory, "WebRoot");
        if (Directory.Exists(webRootRirectory))
        {
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(webRootRirectory),
                RequestPath = string.Empty,
            });
        }

        app.UseRouting();
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapDefaultControllerRoute();

            foreach (var plugin in this.LoadedPluginsList.OfType<IWebPlugin>())
            {
                if (plugin.WebSettings.ConfigureSpaIndex)
                {
                    endpoints.MapGet(plugin.WebSettings.GetBaseHref(), async context => await context.ReturnIndexFile(plugin.WebSettings.WebRootAssembly, plugin.WebSettings.WebRootNamespace).ConfigureAwait(false));
                }

                foreach (var signalRMapping in plugin.WebSettings.GetSignalRMappings())
                {
                    signalRMapping.Map(endpoints);
                }

                foreach (var mvcRouteMapping in plugin.WebSettings.GetMvcRouteMappings())
                {
                    mvcRouteMapping.Map(endpoints);
                }
            }

            foreach (var signalRMapping in this.WebSettings.GetSignalRMappings())
            {
                signalRMapping.Map(endpoints);
            }

            foreach (var mvcRouteMapping in this.WebSettings.GetMvcRouteMappings())
            {
                mvcRouteMapping.Map(endpoints);
            }

            if (this.WebSettings.ConfigureSpaIndex)
            {
                endpoints.MapGet(this.WebSettings.GetBaseHref(), async context => await context.ReturnIndexFile(this.WebSettings.WebRootAssembly, this.WebSettings.WebRootNamespace).ConfigureAwait(false));
                endpoints.MapFallback(async context => await context.ReturnIndexFile(this.WebSettings.WebRootAssembly, this.WebSettings.WebRootNamespace).ConfigureAwait(false));
            }

            this.Configure(app);
        });
    }

    /// <summary>
    /// Configures the IoC Container.
    /// </summary>
    /// <param name="services">The service registry of the container.</param>
    protected void ConfigureServicesInternal(ServiceRegistry services)
    {
        this.Logger.LogTrace(" -- Configuring container for Module: {module}", this.Name);

        this.ConfigureBaseServices(services);

        if (this.WebSettings.CorsPolicy != null)
        {
            services.AddCors(options => options.AddPolicy(this.WebSettings.CorsPolicy.Name, this.WebSettings.CorsPolicy.PolicyBuilder));
        }

        DefaultWebConfiguration.ConfigureWebServices(services, this.WebSettings.WebRootAssembly, this.ApplicationContext.HostingEnvironment == HostingEnvironmentType.Development);

        this.ConfigureContainer(services);
    }

    /// <summary>
    /// Override this method to configure the ASP .Net Core app. Only for modules using Web Host.
    /// </summary>
    /// <param name="app">The application builder object that is used to configure the application's request pipeline.</param>
    protected virtual void Configure(IApplicationBuilder app)
    {
    }

    /// <inheritdoc/>
    protected override void ConfigurePlugin(ServiceRegistry services, TPlugin plugin)
    {
        var mvcBuilder = services.AddMvc();
        mvcBuilder.AddApplicationPart(this.WebSettings.WebRootAssembly);
        if (plugin is IWebPlugin webPlugin)
        {
            webPlugin.WebSettings.ModuleWebPath = this.WebSettings.WebPath;
            if (webPlugin.WebSettings.WebRootAssembly is not null)
            {
                mvcBuilder.AddApplicationPart(webPlugin.WebSettings.WebRootAssembly);
            }
        }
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
            if (conflicted)
            {
                this.Logger.LogError("Could load '{pluginFullName}'. The Web Path for the plugin is conflicting with '{conflictingPluginFullName}'.", plugin.GetType().FullName, p.GetType().FullName);
            }

            return conflicted;
        }).OfType<TPlugin>();
    }
}