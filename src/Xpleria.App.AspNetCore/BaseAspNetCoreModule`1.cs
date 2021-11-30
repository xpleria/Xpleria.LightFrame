// -------------------------------------------------------------------------------
// <copyright file="BaseAspNetCoreModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using Lamar;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.FileProviders;
    using Microsoft.Extensions.Logging;
    using Xpleria.App.AspNetCore.DependencyInjection;
    using Xpleria.App.AspNetCore.Extensions;
    using Xpleria.App.AspNetCore.Settings;
    using Xpleria.App.Enums;
    using Xpleria.App.Extensions;

    /// <summary>
    /// The abstract class for an application module.
    /// </summary>
    /// <typeparam name="TPlugin">The interface to be implemented by the module's plugins.</typeparam>
    public abstract class BaseAspNetCoreModule<TPlugin> : BaseModule<TPlugin>, IAspNetCoreModule
        where TPlugin : IPlugin
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="BaseAspNetCoreModule{TPluginType}"/> class.
        /// </summary>
        /// <param name="moduleName">The name of the module.</param>
        /// <param name="logger">The logging service.</param>
        /// <param name="applicationContainer">The application's IoC Container.</param>
        public BaseAspNetCoreModule(string moduleName, IContainer applicationContainer, ILogger<BaseAspNetCoreModule<TPlugin>> logger)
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

            this.AspNetCoreSettings = new AspNetCoreSettings
            {
                WebRootAssembly = this.GetType().Assembly,
                WebRootNamespace = this.GetType().Namespace + ".WebRoot",
            };

            this.ConfigureSettings(this.AspNetCoreSettings);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="BaseAspNetCoreModule{TPluginType}"/> class.
        /// </summary>
        /// <param name="moduleName">The name of the module.</param>
        /// <param name="moduleWebPath">The URL friendly name of the module without leading or trailing slash.</param>
        /// <param name="logger">The logging service.</param>
        /// <param name="applicationContainer">The application's IoC Container.</param>
        public BaseAspNetCoreModule(string moduleName, string moduleWebPath, IContainer applicationContainer, ILogger<BaseAspNetCoreModule<TPlugin>> logger)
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

            this.AspNetCoreSettings = new AspNetCoreSettings
            {
                WebPath = moduleWebPath,
                WebRootNamespace = this.GetType().Namespace + ".WebRoot",
            };

            this.ConfigureSettings(this.AspNetCoreSettings);
        }

        /// <inheritdoc/>
        public IAspNetCoreSettings AspNetCoreSettings { get; set; }

        /// <inheritdoc/>
        protected override void AddLogging(ServiceRegistry services) => DefaultAspNetCoreConfiguration.AddLogging(services);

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

            if (this.AspNetCoreSettings.CorsPolicy != null)
            {
                app.UseCors(this.AspNetCoreSettings.CorsPolicy.Name);
            }

            app.UseDefaultFiles();
            app.UseStaticFiles(new StaticFileOptions()
            {
                FileProvider = new EmbeddedFileProvider(this.AspNetCoreSettings.WebRootAssembly, this.AspNetCoreSettings.WebRootNamespace),
                RequestPath = this.AspNetCoreSettings.GetBaseHref(),
            });

            foreach (var plugin in this.LoadedPluginsList.OfType<IAspNetCorePlugin>())
            {
                if (plugin.AspNetCoreSettings.WebRootAssembly != null && !string.IsNullOrWhiteSpace(plugin.AspNetCoreSettings.WebRootNamespace?.Trim()))
                {
                    app.UseStaticFiles(new StaticFileOptions()
                    {
                        FileProvider = new EmbeddedFileProvider(plugin.AspNetCoreSettings.WebRootAssembly, plugin.AspNetCoreSettings.WebRootNamespace),
                        RequestPath = plugin.AspNetCoreSettings.GetBaseHref(),
                    });
                }
            }

            var webRootRirectory = Path.Combine(Directory.GetCurrentDirectory(), "WebRoot");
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

                foreach (var plugin in this.LoadedPluginsList.OfType<IAspNetCorePlugin>())
                {
                    if (plugin.AspNetCoreSettings.ConfigureSpaIndex)
                    {
                        endpoints.MapGet(plugin.AspNetCoreSettings.GetBaseHref(), async context => await context.ReturnIndexFile(plugin.AspNetCoreSettings.WebRootAssembly, plugin.AspNetCoreSettings.WebRootNamespace).ConfigureAwait(false));
                    }

                    foreach (var signalRMapping in plugin.AspNetCoreSettings.GetSignalRMappings())
                    {
                        signalRMapping.Map(endpoints);
                    }

                    foreach (var mvcRouteMapping in plugin.AspNetCoreSettings.GetMvcRouteMappings())
                    {
                        mvcRouteMapping.Map(endpoints);
                    }
                }

                foreach (var signalRMapping in this.AspNetCoreSettings.GetSignalRMappings())
                {
                    signalRMapping.Map(endpoints);
                }

                foreach (var mvcRouteMapping in this.AspNetCoreSettings.GetMvcRouteMappings())
                {
                    mvcRouteMapping.Map(endpoints);
                }

                if (this.AspNetCoreSettings.ConfigureSpaIndex)
                {
                    endpoints.MapGet(this.AspNetCoreSettings.GetBaseHref(), async context => await context.ReturnIndexFile(this.AspNetCoreSettings.WebRootAssembly, this.AspNetCoreSettings.WebRootNamespace).ConfigureAwait(false));
                    endpoints.MapFallback(async context => await context.ReturnIndexFile(this.AspNetCoreSettings.WebRootAssembly, this.AspNetCoreSettings.WebRootNamespace).ConfigureAwait(false));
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
            this.Logger.LogTrace($" -- Configuring container for Module: {this.Name}");

            this.ConfigureBaseServices(services);

            if (this.AspNetCoreSettings.CorsPolicy != null)
            {
                services.AddCors(options => options.AddPolicy(this.AspNetCoreSettings.CorsPolicy.Name, this.AspNetCoreSettings.CorsPolicy.PolicyBuilder));
            }

            DefaultAspNetCoreConfiguration.ConfigureAspNetCoreServices(services, this.AspNetCoreSettings.WebRootAssembly, this.ApplicationContext.HostingEnvironment == HostingEnvironmentType.Development);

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
            mvcBuilder.AddApplicationPart(this.AspNetCoreSettings.WebRootAssembly);
            if (plugin is IAspNetCorePlugin aspNetCorePlugin)
            {
                aspNetCorePlugin.AspNetCoreSettings.ModuleWebPath = this.AspNetCoreSettings.WebPath;
                if (aspNetCorePlugin.AspNetCoreSettings.WebRootAssembly is not null)
                {
                    mvcBuilder.AddApplicationPart(aspNetCorePlugin.AspNetCoreSettings.WebRootAssembly);
                }
            }
        }

        /// <summary>
        /// Override this method to configure the ASP .Net Core settings of the module.
        /// </summary>
        /// <param name="aspNetCoreSettings">The ASP .Net Core settings of the module.</param>
        protected virtual void ConfigureSettings(IAspNetCoreSettings aspNetCoreSettings)
        {
        }

        /// <inheritdoc/>
        protected override IEnumerable<TPlugin> IsPluginConflicted(TPlugin plugin)
        {
#pragma warning disable IDE0022 // Use expression body for methods
            return plugin is not IAspNetCorePlugin aspNetCorePlugin || string.IsNullOrEmpty(aspNetCorePlugin.AspNetCoreSettings.WebPath) ? new List<TPlugin>() : this.LoadedPluginsList.OfType<IAspNetCorePlugin>().Where(p =>
            {
                var conflicted = p.AspNetCoreSettings.WebPath.Equals(aspNetCorePlugin.AspNetCoreSettings.WebPath, StringComparison.InvariantCulture);
                if (conflicted)
                {
                    this.Logger.LogError($"Could load '{plugin.GetType().FullName}'. The Web Path for the plugin is conflicting with '{p.GetType().FullName}'.");
                }

                return conflicted;
            }).OfType<TPlugin>();
#pragma warning restore IDE0022 // Use expression body for methods
        }
    }
}
