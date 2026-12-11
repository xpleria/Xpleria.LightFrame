// -------------------------------------------------------------------------------
// <copyright file="ConfigUpdateResult.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Configuration;

/// <summary>
/// The outcome of a partial (hub-style) update of a component's section. Updates are all-or-
/// nothing: on failure nothing was written and <see cref="Error"/> says why.
/// </summary>
public sealed record ConfigUpdateResult
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigUpdateResult"/> record.
    /// </summary>
    /// <param name="success">Whether the update was applied and written.</param>
    /// <param name="error">The structured error message when the update was rejected.</param>
    private ConfigUpdateResult(bool success, string? error)
    {
        this.Success = success;
        this.Error = error;
    }

    /// <summary>
    /// Gets a value indicating whether the update was applied and written.
    /// </summary>
    public bool Success { get; }

    /// <summary>
    /// Gets the reason the update was rejected, or <see langword="null"/> on success.
    /// </summary>
    public string? Error { get; }

    /// <summary>
    /// Creates a successful result.
    /// </summary>
    /// <returns>A successful <see cref="ConfigUpdateResult"/>.</returns>
    public static ConfigUpdateResult Ok() => new(true, null);

    /// <summary>
    /// Creates a rejected result; the file was not modified.
    /// </summary>
    /// <param name="error">Why the update was rejected.</param>
    /// <returns>A failed <see cref="ConfigUpdateResult"/>.</returns>
    public static ConfigUpdateResult Fail(string error) => new(false, error);
}
