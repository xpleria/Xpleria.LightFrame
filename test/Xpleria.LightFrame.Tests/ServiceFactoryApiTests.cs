// -------------------------------------------------------------------------------
// <copyright file="ServiceFactoryApiTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Reflection;
using System.Threading.Tasks;
using Xpleria.LightFrame;
using Xunit;

/// <summary>
/// Pins the public application factory entry-point shape.
/// </summary>
public sealed class ServiceFactoryApiTests
{
    /// <summary>
    /// Application factory entry points use one application type and do not retain the unused config type.
    /// </summary>
    [Fact]
    public void ApplicationEntryPoints_UseSingleApplicationTypeParameter()
    {
        AssertApplicationFactoryShape(typeof(ServiceFactory));
    }

    /// <summary>
    /// The deprecated Topshelf factory keeps the single-application-type entry-point shape.
    /// </summary>
    [Fact]
    public void TopshelfApplicationEntryPoints_UseSingleApplicationTypeParameter()
    {
        var assembly = Assembly.Load("Xpleria.LightFrame.Topshelf");
        var factoryType = assembly.GetType("Xpleria.LightFrame.Topshelf.ServiceFactory", throwOnError: true);
        Assert.NotNull(factoryType);
        AssertApplicationFactoryShape(factoryType);
    }

    /// <summary>
    /// RunApplication and RunApplicationAsync accept a BaseApplication subclass whose constructor takes
    /// dependency-injected arguments; the former new() constraint rejected every such application.
    /// </summary>
    [Fact]
    public void RunApplicationEntryPoints_AcceptApplicationWithDependencyInjectionConstructor()
    {
        // Compile-level proof: the lambdas bind the generic methods to a DI-constructed application.
        // They are never invoked, because invoking them would start a real host.
        Action run = () => ServiceFactory.RunApplication<GenericServiceSpineTests.SpineProbeApplication>();
        Func<Task> runAsync = () => ServiceFactory.RunApplicationAsync<GenericServiceSpineTests.SpineProbeApplication>();

        Assert.NotNull(run);
        Assert.NotNull(runAsync);
    }

    private static void AssertApplicationFactoryShape(Type factoryType)
    {
        var methods = factoryType.GetMethods(BindingFlags.Public | BindingFlags.Static);

        Assert.Single(methods, method => string.Equals(method.Name, "RunApplication", StringComparison.Ordinal) && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1);
        Assert.Single(methods, method => string.Equals(method.Name, "RunApplicationAsync", StringComparison.Ordinal) && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1);
        Assert.DoesNotContain(methods, method => string.Equals(method.Name, "Run", StringComparison.Ordinal) && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 2);
        Assert.DoesNotContain(methods, method => string.Equals(method.Name, "RunAsync", StringComparison.Ordinal) && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 2);
    }
}
