// -------------------------------------------------------------------------------
// <copyright file="LoadableElementTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Threading.Tasks;
using Xpleria.LightFrame.Tests.Fixtures;
using Xunit;

/// <summary>
/// Tests for the load moment contract (<c>ILoadableElement</c>) as implemented by
/// <see cref="Xpleria.LightFrame.BaseModule{TComponent, TPlugin}"/>: single-flight, self-load from
/// <c>InitAsync</c>, and a failed load cached rather than retried.
/// </summary>
public sealed class LoadableElementTests
{
    /// <summary>
    /// Tests that the load step runs once and that a later <see cref="Xpleria.LightFrame.BaseModule{TComponent, TPlugin}.InitAsync"/>
    /// self-load is a no-op — the single-flight task is shared.
    /// </summary>
    [Fact]
    public async Task LoadAsync_LoadsOnce_InitAsyncSelfLoadIsNoOp()
    {
        var module = new TestModule();

        await module.LoadAsync(TestContext.Current.CancellationToken);
        Assert.True(module.IsLoaded);
        Assert.Equal(1, module.ConfigureModuleCallCount);

        await module.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, module.ConfigureModuleCallCount);

        await module.InitAsync(TestContext.Current.CancellationToken);
        Assert.True(module.Initialized);
        Assert.Equal(1, module.ConfigureModuleCallCount);
        Assert.NotNull(module.ModuleProvider);
    }

    /// <summary>
    /// Tests that <c>InitAsync</c> alone performs the load step (model-2 self-load), keeping the
    /// legacy ordering intact.
    /// </summary>
    [Fact]
    public async Task InitAsync_SelfLoads()
    {
        var module = new TestModule();

        Assert.False(module.IsLoaded);
        await module.InitAsync(TestContext.Current.CancellationToken);

        Assert.True(module.IsLoaded);
        Assert.True(module.Initialized);
        Assert.Equal(1, module.ConfigureModuleCallCount);
        Assert.Equal(1, module.BeforeInitCallCount);
    }

    /// <summary>
    /// Tests that a failed load is cached, not retried: the second caller observes the same
    /// exception and <c>ConfigureModule</c> still ran only once.
    /// </summary>
    [Fact]
    public async Task FailedLoad_IsCachedNotRetried()
    {
        var module = new TestModule(onConfigureModule: () => throw new InvalidOperationException("load failed"));

        var first = await Assert.ThrowsAsync<InvalidOperationException>(() => module.LoadAsync(TestContext.Current.CancellationToken));
        Assert.Equal("load failed", first.Message);

        var second = await Assert.ThrowsAsync<InvalidOperationException>(() => module.LoadAsync(TestContext.Current.CancellationToken));
        Assert.Equal("load failed", second.Message);
        Assert.Equal(1, module.ConfigureModuleCallCount);

        // InitAsync after a failed load must also observe the same cached fault, never re-run.
        var third = await Assert.ThrowsAsync<InvalidOperationException>(() => module.InitAsync(TestContext.Current.CancellationToken));
        Assert.Equal("load failed", third.Message);
        Assert.Equal(1, module.ConfigureModuleCallCount);
    }
}
