// -------------------------------------------------------------------------------
// <copyright file="InstanceLockTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using System.Threading;
using Xpleria.LightFrame.ServiceHosting;
using Xunit;

/// <summary>
/// Tests for the per-instance file lock that replaces process-name counting: contention is
/// detected atomically, distinct instances do not exclude each other, and the lock is released on
/// dispose.
/// </summary>
public sealed class InstanceLockTests : IDisposable
{
    private readonly string lockDirectory;

    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="InstanceLockTests"/> class with a per-test
    /// lock directory so tests never contend with (or on) the machine-scoped default.
    /// </summary>
    public InstanceLockTests()
    {
        this.lockDirectory = Path.Combine(Path.GetTempPath(), "lf-locks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.lockDirectory);
    }

    /// <summary>
    /// Tests that a second acquisition of the same (application, instance) pair is rejected —
    /// atomically, by the file share mode.
    /// </summary>
    [Fact]
    public void TryAcquire_SecondAcquisitionOfSameInstance_Fails()
    {
        using (var first = InstanceLock.TryAcquire("app", "default", this.lockDirectory))
        {
            Assert.NotNull(first);

            using (var second = InstanceLock.TryAcquire("app", "default", this.lockDirectory))
            {
                Assert.Null(second);
            }
        }
    }

    /// <summary>
    /// Tests that a different instance name (<c>-i/--instance</c>) is allowed to start — the lock
    /// is per instance.
    /// </summary>
    [Fact]
    public void TryAcquire_DifferentInstances_DoNotExclude()
    {
        using var first = InstanceLock.TryAcquire("app", "one", this.lockDirectory);
        using var second = InstanceLock.TryAcquire("app", "two", this.lockDirectory);

        Assert.NotNull(first);
        Assert.NotNull(second);
    }

    /// <summary>
    /// Tests that releasing the lock (service stop / process exit) lets the next instance start.
    /// </summary>
    [Fact]
    public void Dispose_ReleasesLock()
    {
        var first = InstanceLock.TryAcquire("app", "default", this.lockDirectory);
        Assert.NotNull(first);

        first.Dispose();
        first.Dispose(); // idempotent

        using (var second = InstanceLock.TryAcquire("app", "default", this.lockDirectory))
        {
            Assert.NotNull(second);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Removes the per-test lock directory.
    /// </summary>
    /// <param name="disposing">Whether the object is being disposed.</param>
    private void Dispose(bool disposing)
    {
        if (this.disposed)
        {
            return;
        }

        if (disposing)
        {
            try
            {
                if (Directory.Exists(this.lockDirectory))
                {
                    Directory.Delete(this.lockDirectory, recursive: true);
                }
            }
            catch (IOException)
            {
                // Best-effort lock-directory cleanup; a lingering handle must not mask test results.
            }
        }

        this.disposed = true;
    }
}
