// -------------------------------------------------------------------------------
// <copyright file="SingletonRegistrationConvention`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.DependencyInjection;

using System;
using System.Linq;
using JasperFx.Core.TypeScanning;
using Lamar;
using Lamar.Scanning.Conventions;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// A registration convention class for registering singletons.
/// </summary>
/// <typeparam name="TType">The type of the registration.</typeparam>
public class SingletonRegistrationConvention<TType> : IRegistrationConvention
    where TType : class
{
    /// <inheritdoc/>
    public void ScanTypes(TypeSet types, ServiceRegistry services)
    {
        if (types is null)
        {
            throw new ArgumentNullException(nameof(types));
        }

        // Only work on concrete types
        foreach (var type in types.FindTypes(TypeClassification.Concretes | TypeClassification.Closed).ToList())
        {
            if (type.GetInterfaces().Contains(typeof(TType)))
            {
                services.AddSingleton(typeof(TType), type);
            }
        }
    }
}