// -------------------------------------------------------------------------------
// <copyright file="CorsPolicy.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Cors
{
    using System;
    using Microsoft.AspNetCore.Cors.Infrastructure;

    /// <summary>
    /// The CORS policy class.
    /// </summary>
    public class CorsPolicy : ICorsPolicy
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="CorsPolicy"/> class.
        /// </summary>
        /// <param name="name">The name of the CORS policy.</param>
        /// <param name="policyBuilder">The CORS policy bulder action.</param>
        public CorsPolicy(string name, Action<CorsPolicyBuilder> policyBuilder)
        {
            this.Name = name;
            this.PolicyBuilder = policyBuilder;
        }

        /// <inheritdoc/>
        public string Name { get; }

        /// <inheritdoc/>
        public Action<CorsPolicyBuilder> PolicyBuilder { get; }
    }
}
