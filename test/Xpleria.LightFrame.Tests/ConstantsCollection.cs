// -------------------------------------------------------------------------------
// <copyright file="ConstantsCollection.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using Xunit;

/// <summary>
/// The xUnit collection for every test that mutates the static <see cref="Constants"/> state.
/// xUnit parallelizes by collection, so tests that call
/// <see cref="Constants.ResetForTests"/> or <see cref="Constants.Initialize"/> must share one
/// collection or they race. This collection is the documented home for such tests until the
/// resolution seam (Phase 1) removes the need for it entirely.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConstantsCollection
{
    /// <summary>
    /// The name of the collection.
    /// </summary>
    public const string Name = "Constants";
}