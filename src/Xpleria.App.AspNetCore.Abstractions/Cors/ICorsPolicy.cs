// -------------------------------------------------------------------------------
// <copyright file="ICorsPolicy.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Cors
{
    using System;
    using Microsoft.AspNetCore.Cors.Infrastructure;

    /// <summary>
    /// The interface for CORS policy.
    /// </summary>
    public interface ICorsPolicy
    {
        /// <summary>
        /// Gets the CORS policy name.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Gets the CORS policy builder action.
        /// </summary>
        Action<CorsPolicyBuilder> PolicyBuilder { get; }
    }
}