// -------------------------------------------------------------------------------
// <copyright file="LightFrameHostStartException.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Hosting;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

/// <summary>
/// Adds host-operation context to a startup failure without discarding the original exception.
/// </summary>
/// <remarks>
/// <see cref="Exception.InnerException"/> retains the original exception and stack. <see cref="Context"/>
/// contains the non-secret configuration values needed to identify the failing host operation.
/// </remarks>
public sealed class LightFrameHostStartException : Exception
{
    /// <summary>Initializes an empty exception instance.</summary>
    public LightFrameHostStartException()
        : base()
    {
        this.HostKind = "Unknown";
        this.Operation = "unknown operation";
        this.Context = new ReadOnlyDictionary<string, string?>(new Dictionary<string, string?>(StringComparer.Ordinal));
    }

    /// <summary>Initializes an exception with the specified message.</summary>
    /// <param name="message">The exception message.</param>
    public LightFrameHostStartException(string message)
        : base(message)
    {
        this.HostKind = "Unknown";
        this.Operation = "unknown operation";
        this.Context = new ReadOnlyDictionary<string, string?>(new Dictionary<string, string?>(StringComparer.Ordinal));
    }

    /// <summary>Initializes an exception with the specified message and inner exception.</summary>
    /// <param name="message">The exception message.</param>
    /// <param name="innerException">The inner exception.</param>
    public LightFrameHostStartException(string message, Exception innerException)
        : base(message, innerException)
    {
        this.HostKind = "Unknown";
        this.Operation = "unknown operation";
        this.Context = new ReadOnlyDictionary<string, string?>(new Dictionary<string, string?>(StringComparer.Ordinal));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LightFrameHostStartException"/> class.
    /// </summary>
    /// <param name="hostKind">The hosting implementation, such as Cloud, SelfHost, or Topshelf.</param>
    /// <param name="operation">The host operation that failed.</param>
    /// <param name="context">Relevant, non-secret input values for the failed operation.</param>
    /// <param name="innerException">The original failure.</param>
    public LightFrameHostStartException(string hostKind, string operation, IReadOnlyDictionary<string, string?> context, Exception innerException)
        : base(CreateMessage(hostKind, operation, context, innerException), innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostKind);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(innerException);

        this.HostKind = hostKind;
        this.Operation = operation;
        this.Context = new ReadOnlyDictionary<string, string?>(new Dictionary<string, string?>(context, StringComparer.Ordinal));
    }

    /// <summary>Gets the hosting implementation that failed.</summary>
    public string HostKind { get; }

    /// <summary>Gets the operation that failed.</summary>
    public string Operation { get; }

    /// <summary>Gets the captured input values relevant to the failure.</summary>
    public IReadOnlyDictionary<string, string?> Context { get; }

    private static string CreateMessage(string hostKind, string operation, IReadOnlyDictionary<string, string?> context, Exception innerException)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(innerException);

        var details = string.Join(", ", context.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value ?? "<null>"}"));
        var suffix = details.Length == 0 ? string.Empty : $" Context: {details}.";
        return $"{hostKind} failed to {operation}.{suffix} Cause: {innerException.Message}";
    }
}
