// -------------------------------------------------------------------------------
// <copyright file="CorsPolicy.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Web.Cors;

using System;
using Microsoft.AspNetCore.Cors.Infrastructure;

/// <summary>
/// The CORS policy class.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="CorsPolicy"/> class.
/// </remarks>
/// <param name="name">The name of the CORS policy.</param>
/// <param name="policyBuilder">The CORS policy bulder action.</param>
public class CorsPolicy(string name, Action<CorsPolicyBuilder> policyBuilder) : ICorsPolicy
{
    /// <inheritdoc/>
    public string Name { get; } = name;

    /// <inheritdoc/>
    public Action<CorsPolicyBuilder> PolicyBuilder { get; } = policyBuilder;
}