// -------------------------------------------------------------------------------
// <copyright file="UrlStringExtension.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Extensions;

using System.Text.RegularExpressions;

/// <summary>
/// An extension class for the string type.
/// </summary>
public static class UrlStringExtension
{
    /// <summary>
    /// The shared timeout for the URL-friendly regex transformations: the patterns are static and
    /// linear, but the runtime inputs are not trusted, so each call is bounded (S6444).
    /// </summary>
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// A string extension method that converts the specified string to a URL friendly string.
    /// </summary>
    /// <param name="sourceString">The source string.</param>
    /// <returns>The URL friendly string.</returns>
    public static string ToUrlFriendly(this string sourceString)
    {
        if (string.IsNullOrEmpty(sourceString))
        {
            return string.Empty;
        }

        return Regex.Replace(
            Regex.Replace(
                Regex.Replace(sourceString.ToLowerInvariant(), @"[^a-z0-9\s-]", string.Empty, RegexOptions.None, RegexTimeout),
                @"\s+",
                " ",
                RegexOptions.None,
                RegexTimeout).Trim(),
            @"\s",
            "-",
            RegexOptions.None,
            RegexTimeout);
    }

    /// <summary>
    ///  Gets the absolute path for the given base HREF and relative path.
    /// </summary>
    /// <param name="relativePath">The relative path.</param>
    /// <param name="baseHref">The base HREF. Default is empty string.</param>
    /// <param name="leadingSlash">Whether leading slash is to be included. Default is true.</param>
    /// <param name="trailingSlash">Whether trailing slash is to be included. Default is false.</param>
    /// <returns>The absolute path for the given base HREF and relative path.</returns>
    public static string GetAbsolutePath(this string relativePath, string baseHref = "/", bool leadingSlash = true, bool trailingSlash = false)
    {
        if (string.IsNullOrEmpty(relativePath))
        {
            relativePath = string.Empty;
        }

        relativePath = relativePath.Trim('/');

        if (string.IsNullOrEmpty(baseHref))
        {
            return (leadingSlash ? "/" : string.Empty) + relativePath + (relativePath.Length > 0 && trailingSlash ? "/" : string.Empty);
        }
        else
        {
            baseHref = baseHref.Trim('/');
            return (leadingSlash ? "/" : string.Empty) + baseHref + "/" + relativePath + (trailingSlash ? "/" : string.Empty);
        }
    }
}