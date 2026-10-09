// -------------------------------------------------------------------------------
// <copyright file="TestModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xpleria.LightFrame;
using Xpleria.LightFrame.DependencyInjection;

/// <summary>
/// A <see cref="BaseModule{TComponent, TPlugin}"/> whose load step is observable: it counts
/// <see cref="ConfigureModule"/> invocations and can be made to fail on demand.
/// </summary>
public sealed class TestModule : BaseModule<TestComponent, TestPlugin>
{
    private readonly Action onConfigureModule;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestModule"/> class.
    /// </summary>
    /// <param name="onConfigureModule">Invoked by <see cref="ConfigureModule"/>; defaults to a no-op.</param>
    public TestModule(Action? onConfigureModule = null)
        : base("TestModule", CreateProvider(), CreateLogger())
    {
        this.onConfigureModule = onConfigureModule ?? (() => { });
    }

    /// <summary>
    /// Gets the number of times <see cref="ConfigureModule"/> has run.
    /// </summary>
    public int ConfigureModuleCallCount { get; private set; }

    /// <summary>
    /// Gets the number of times the load moment ran <see cref="OnBeforeInitAsync"/>.
    /// </summary>
    public int BeforeInitCallCount { get; private set; }

    /// <summary>
    /// Gets the module's per-module service provider once the host-start step ran.
    /// </summary>
    public IServiceProvider? ModuleProvider => this.ServiceProvider;

    /// <summary>
    /// Gets a value indicating whether the module has completed initialization.
    /// </summary>
    public bool Initialized => this.IsInitialized;

    /// <inheritdoc/>
    protected override void ConfigureModule()
    {
        this.ConfigureModuleCallCount++;
        this.onConfigureModule();
    }

    /// <inheritdoc/>
    protected override Task OnBeforeInitAsync(CancellationToken cancellationToken = default)
    {
        this.BeforeInitCallCount++;
        return base.OnBeforeInitAsync(cancellationToken);
    }

    private static IServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IApplicationContext>(new TestApplicationContext(new ServiceCollection().BuildServiceProvider()));
        return services.BuildServiceProvider();
    }

    private static ILogger<BaseModule<TestComponent, TestPlugin>> CreateLogger() => NullLogger<BaseModule<TestComponent, TestPlugin>>.Instance;
}
