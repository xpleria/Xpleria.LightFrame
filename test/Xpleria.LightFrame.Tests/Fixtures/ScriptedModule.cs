// -------------------------------------------------------------------------------
// <copyright file="ScriptedModule.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests.Fixtures;

using System;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xpleria.LightFrame;

/// <summary>
/// A <see cref="BaseModule{TComponent, TPlugin}"/> whose per-module service registrations are
/// scripted by the test, so two instances can register different implementations of the same
/// service interface and the per-module providers can be shown to stay separate.
/// </summary>
public sealed class ScriptedModule(Action<IServiceCollection>? onConfigureServices = null)
    : BaseModule<TestComponent, TestPlugin>("ScriptedModule", CreateProvider(), CreateLogger())
{
    /// <summary>
    /// Gets the module's per-module service provider once the host-start step ran.
    /// </summary>
    public IServiceProvider? ModuleProvider => this.ServiceProvider;

    /// <inheritdoc/>
    protected override void ConfigureServices(IServiceCollection services)
    {
        onConfigureServices?.Invoke(services);
    }

    private static IServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IApplicationContext>(new TestApplicationContext(new ServiceCollection().BuildServiceProvider()));
        return services.BuildServiceProvider();
    }

    private static ILogger<BaseModule<TestComponent, TestPlugin>> CreateLogger() =>
        NullLogger<BaseModule<TestComponent, TestPlugin>>.Instance;
}
