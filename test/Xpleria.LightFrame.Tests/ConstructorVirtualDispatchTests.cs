// -------------------------------------------------------------------------------
// <copyright file="ConstructorVirtualDispatchTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging.Abstractions;
using Xpleria.LightFrame.Config;
using Xpleria.LightFrame.Enums;
using Xpleria.LightFrame.SelfHost;
using Xpleria.LightFrame.Service;
using Xpleria.LightFrame.Web.Settings;
using Xunit;

/// <summary>
/// Guards against overridable members being invoked before derived construction completes.
/// </summary>
[Collection(BuildConfigurationCollection.Name)]
public sealed class ConstructorVirtualDispatchTests
{
    /// <summary>
    /// The self-host settings hook runs after derived construction, before pipeline configuration.
    /// </summary>
    [Fact]
    public async Task ConfigureSettings_RunsAfterDerivedConstruction()
    {
        var application = new ProbeSelfHostApplication(
            new ApplicationStartupConfig(HostingEnvironmentType.Development, ServiceInfo.Default(), CancellationToken.None),
            NullLogger<SelfHostApplication>.Instance);

        Assert.False(application.SettingsHookCalled);

        var builder = WebApplication.CreateBuilder();
        await using var webApp = builder.Build();
        application.ConfigureApp(webApp);

        Assert.True(application.SettingsHookCalled);
        Assert.True(application.SettingsHookObservedCompletedConstruction);
    }

    /// <summary>
    /// The default self-host settings are initialized without invoking an overridable setter.
    /// </summary>
    [Fact]
    public void SelfHostSettingsDefault_DoesNotInvokeOverriddenSetterDuringConstruction()
    {
        var application = new SelfHostSettingsSetterProbeApplication(
            new ApplicationStartupConfig(HostingEnvironmentType.Development, ServiceInfo.Default(), CancellationToken.None),
            NullLogger<SelfHostApplication>.Instance);

        Assert.False(application.SetterCalled);
        Assert.Equal(new Uri("http://127.0.0.1:7230"), Assert.IsAssignableFrom<ISelfHostSettings>(application.SelfHostSettings).Url);
    }

    /// <summary>
    /// The base element initializes its name without invoking an overridable setter.
    /// </summary>
    [Fact]
    public void BaseElement_Constructor_DoesNotInvokeOverriddenNameSetter()
    {
        var element = new NameSetterProbeElement("probe-element");

        Assert.False(element.SetterCalled);
        Assert.Equal("probe-element", element.Name);
    }

    /// <summary>
    /// Both web-settings constructors initialize their namespace without invoking an overridable setter.
    /// </summary>
    [Fact]
    public void WebSettings_DefaultConstructor_DoesNotInvokeOverriddenNamespaceSetter()
    {
        var settings = new WebSettingsSetterProbe();

        Assert.False(settings.SetterCalled);
        Assert.Equal(typeof(WebSettingsSetterProbe).Namespace, settings.WebRootNamespace);
        Assert.Equal(typeof(WebSettingsSetterProbe).Assembly, settings.WebRootAssembly);
    }

    /// <summary>
    /// The explicit web-root namespace is preserved without invoking an overridable setter.
    /// </summary>
    [Fact]
    public void WebSettings_ExplicitConstructor_DoesNotInvokeOverriddenNamespaceSetter()
    {
        var assembly = typeof(WebSettingsSetterProbe).Assembly;
        var settings = new WebSettingsSetterProbe(assembly, "Explicit.WebRoot");

        Assert.False(settings.SetterCalled);
        Assert.Equal("Explicit.WebRoot", settings.WebRootNamespace);
        Assert.Equal(assembly, settings.WebRootAssembly);
    }

    /// <summary>
    /// The resource-loading constructor initializes the schema without invoking an overridable setter.
    /// </summary>
    [Fact]
    public void JsonConfig_SchemaConstructor_DoesNotInvokeOverriddenSetter()
    {
        var config = new SchemaSetterProbeConfig();

        Assert.False(config.SetterCalled);
        Assert.Contains("$schema", config.Schema, StringComparison.Ordinal);
    }

    private sealed class SchemaSetterProbeConfig : JsonConfig
    {
        public SchemaSetterProbeConfig()
            : base("Xpleria.LightFrame.Tests.Schemas.valid.schema.json")
        {
        }

        public bool SetterCalled { get; private set; }

        public override string Schema
        {
            get => base.Schema;
            set
            {
                this.SetterCalled = true;
                base.Schema = value;
            }
        }
    }

    private sealed class NameSetterProbeElement : BaseElement
    {
        public NameSetterProbeElement(string name)
            : base(name, ComponentType.Application)
        {
        }

        public bool SetterCalled { get; private set; }

        public override string Name
        {
            get => base.Name;
            protected set
            {
                this.SetterCalled = true;
                base.Name = value;
            }
        }
    }

    private sealed class WebSettingsSetterProbe : WebSettings
    {
        public WebSettingsSetterProbe()
        {
        }

        public WebSettingsSetterProbe(System.Reflection.Assembly assembly, string webRootNamespace)
            : base(assembly, webRootNamespace)
        {
        }

        public bool SetterCalled { get; private set; }

        public override string WebRootNamespace
        {
            get => base.WebRootNamespace;
            set
            {
                this.SetterCalled = true;
                base.WebRootNamespace = value;
            }
        }
    }

    private sealed class SelfHostSettingsSetterProbeApplication : SelfHostApplication
    {
        public SelfHostSettingsSetterProbeApplication(IApplicationStartupConfig startupConfig, Microsoft.Extensions.Logging.ILogger<SelfHostApplication> logger)
            : base(startupConfig, logger)
        {
        }

        public bool SetterCalled { get; private set; }

        public override ISelfHostSettings? SelfHostSettings
        {
            get => base.SelfHostSettings;
            protected set
            {
                this.SetterCalled = true;
                base.SelfHostSettings = value;
            }
        }
    }

    private sealed class ProbeSelfHostApplication : SelfHostApplication
    {
        private readonly bool derivedConstructionComplete;

        public ProbeSelfHostApplication(IApplicationStartupConfig startupConfig, Microsoft.Extensions.Logging.ILogger<SelfHostApplication> logger)
            : base(startupConfig, logger)
        {
            this.derivedConstructionComplete = true;
            this.WebSettings = new WebSettings();
        }

        public bool SettingsHookCalled { get; private set; }

        public bool SettingsHookObservedCompletedConstruction { get; private set; }

        protected override void ConfigureSettings(ISelfHostSettings selfHostSettings)
        {
            this.SettingsHookCalled = true;
            this.SettingsHookObservedCompletedConstruction = this.derivedConstructionComplete;
            selfHostSettings.EnableFrameworkHubs = false;
        }
    }
}
