// -------------------------------------------------------------------------------
// <copyright file="ModuleProviderTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using Microsoft.Extensions.DependencyInjection;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Pins the per-module DI isolation the framework is credited with: each module builds its own
/// <see cref="IServiceProvider"/> in its host-start step, so one module's registrations never
/// leak into another's. Scrutor (P3) populates the registrations; it does not replace the
/// per-module provider with keyed services in one root container.
/// </summary>
public sealed class ModuleProviderTests
{
    /// <summary>
    /// Tests that two modules registering different implementations of the same service
    /// interface resolve their own implementation from their own provider, and neither sees the
    /// other's registration.
    /// </summary>
    [Fact]
    public async System.Threading.Tasks.Task InitAsync_BuildsPerModuleProvider_IsolatedAcrossModules()
    {
        var moduleA = new ScriptedModule(services => services.AddSingleton<ISharedService, ServiceFromModuleA>());
        var moduleB = new ScriptedModule(services => services.AddSingleton<ISharedService, ServiceFromModuleB>());

        await moduleA.InitAsync(TestContext.Current.CancellationToken);
        await moduleB.InitAsync(TestContext.Current.CancellationToken);

        var providerA = moduleA.ModuleProvider;
        var providerB = moduleB.ModuleProvider;
        Assert.NotNull(providerA);
        Assert.NotNull(providerB);

        Assert.IsType<ServiceFromModuleA>(providerA.GetRequiredService<ISharedService>());
        Assert.IsType<ServiceFromModuleB>(providerB.GetRequiredService<ISharedService>());

        // Exactly one implementation per provider — module A's registration is not visible to
        // module B's provider or vice versa.
        Assert.Single(providerA.GetServices<ISharedService>());
        Assert.Single(providerB.GetServices<ISharedService>());
    }

    /// <summary>
    /// The service interface two modules register separately.
    /// </summary>
    private interface ISharedService
    {
    }

    /// <summary>
    /// Module A's implementation.
    /// </summary>
    private sealed class ServiceFromModuleA : ISharedService
    {
    }

    /// <summary>
    /// Module B's implementation.
    /// </summary>
    private sealed class ServiceFromModuleB : ISharedService
    {
    }
}
