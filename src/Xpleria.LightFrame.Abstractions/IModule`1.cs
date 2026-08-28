// -------------------------------------------------------------------------------
// <copyright file="IModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

/// <summary>
/// The interface for an Application Module.
/// </summary>
/// <typeparam name="TComponent">The type of the component.</typeparam>
public interface IModule<TComponent>
    where TComponent : IComponent
{
    /// <summary>
    /// Gets the loaded feature components that implement the specified module-defined interface.
    /// </summary>
    /// <returns>A copy of the loaded components implementing <typeparamref name="TComponent"/>.</returns>
    IList<TComponent> GetLoadedComponents();
}
