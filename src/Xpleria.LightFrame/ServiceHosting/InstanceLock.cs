// -------------------------------------------------------------------------------
// <copyright file="InstanceLock.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.ServiceHosting;

using System;
using System.IO;
using System.Threading;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Logging;

/// <summary>
/// A per-instance file lock that replaces process-name counting as the single-instance guard:
/// the lock is per instance (<c>-i/--instance</c>) and lives in a writable, machine-scoped
/// directory, so it works for a Windows service (which runs as LocalSystem) and across user
/// accounts, which process-name counting and named mutexes/semaphores do not.
/// </summary>
/// <remarks>
/// Lifetime is deliberately simple: the lock is held by an open <see cref="FileStream"/> with
/// <see cref="FileShare.None"/> — the atomic guard, portable across Windows and Unix — and is
/// released on <see cref="IDisposable.Dispose"/> or process exit. There is no
/// <c>FileOptions.DeleteOnClose</c>: with it, one instance's exit can unlink the file while
/// another still holds a lock on the now-deleted inode, after which a third instance creates a
/// fresh file and locks that — two instances running at once on Unix. Leaving a stale, empty
/// lock file behind is harmless: liveness comes from holding the lock, not from the file's
/// existence. (A named <see cref="System.Threading.Mutex"/> was rejected: it is thread-affine and
/// does not compose with <c>await</c>, and its default session scoping means two instances
/// running as different users would not see each other.)
/// </remarks>
public sealed class InstanceLock : IDisposable
{
    private static readonly ILogger Logger = LogFactory.GetLogger(typeof(InstanceLock).FullName!);

    private FileStream? lockFile;

    private InstanceLock(FileStream lockFile, string lockPath)
    {
        this.lockFile = lockFile;
        this.LockPath = lockPath;
    }

    /// <summary>
    /// Gets the full path of the lock file backing this instance.
    /// </summary>
    public string LockPath { get; }

    /// <summary>
    /// Tries to acquire the per-instance lock for the given application and instance.
    /// </summary>
    /// <param name="applicationName">The application name, used for the lock file name.</param>
    /// <param name="instanceName">The instance name (<c>-i/--instance</c>); the lock is per instance.</param>
    /// <param name="lockDirectory">
    /// Overrides the machine-scoped lock directory — for tests. Production callers omit it.
    /// </param>
    /// <returns>
    /// The acquired lock, or <see langword="null"/> when another instance is already running or
    /// the lock directory is unusable. Only a sharing violation means "another instance";
    /// permissions and other I/O failures are reported as the errors they are, never as contention.
    /// </returns>
    public static InstanceLock? TryAcquire(string applicationName, string instanceName, string? lockDirectory = null)
    {
        var lockDirectoryActual = lockDirectory ?? MachineScopedLockDirectory();
        Directory.CreateDirectory(lockDirectoryActual);
        var lockPath = Path.Combine(lockDirectoryActual, $"{applicationName}.{instanceName}.lock");

        try
        {
            var acquiredLockFile = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1);
            return new InstanceLock(acquiredLockFile, lockPath);
        }
        catch (IOException ex) when (IsSharingViolation(ex))
        {
            Logger.LogError(ex, "Another '{Instance}' instance is already running (lock: {LockPath}).", instanceName, lockPath);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.LogError(ex, "Could not acquire the instance lock at '{LockPath}': {Message}", lockPath, ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Releases the lock. Safe to call more than once.
    /// </summary>
    public void Dispose()
    {
        this.lockFile?.Dispose();
        this.lockFile = null;
    }

    /// <summary>
    /// A writable, machine-scoped directory: <c>C:\ProgramData</c> on Windows (shared across
   /// users, writable by a LocalSystem service); <c>/var/run/xpleria-lightframe</c> on Unix for a
    /// system service, falling back to the per-user temp directory when that is not writable.
    /// </summary>
    /// <remarks>
    /// <see cref="AppContext.BaseDirectory"/> is wrong on both counts — it blocks distinct
    /// instances of the same install and can be read-only for a service — and
    /// <see cref="Path.GetTempPath"/> is per-user on Windows, so it is not machine-scoped.
    /// </remarks>
    /// <returns>The machine-scoped lock directory.</returns>
    private static string MachineScopedLockDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Xpleria.LightFrame");
        }

        var run = "/var/run/xpleria-lightframe";
        try
        {
            Directory.CreateDirectory(run);
            return run;
        }
        catch (UnauthorizedAccessException)
        {
            return Path.Combine(Path.GetTempPath(), "xpleria-lightframe");
        }
    }

    /// <summary>
    /// Windows reports a sharing violation as <c>ERROR_SHARING_VIOLATION</c> (32 ⇒ HRESULT
    /// 0x80070020). Unix: .NET enforces <see cref="FileShare"/> via advisory locks and reports a
    /// held lock with the same "being used by another process" wording, so this one check covers
    /// both. A bare substring like "locked" is deliberately not matched — it also matches
    /// unrelated I/O messages and would misreport a real failure as contention.
    /// </summary>
    /// <param name="ex">The I/O exception to classify.</param>
    /// <returns>Whether the exception means "another instance holds the lock".</returns>
    private static bool IsSharingViolation(IOException ex) =>
        ex.HResult == unchecked((int)0x80070020)
        || ex.Message.Contains("being used by another process", StringComparison.OrdinalIgnoreCase);
}
