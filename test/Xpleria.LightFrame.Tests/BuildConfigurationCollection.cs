// -------------------------------------------------------------------------------
// <copyright file="BuildConfigurationCollection.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using Xunit;

/// <summary>
/// The xUnit collection for tests that touch process-wide environment variables or the real
/// <see cref="Xpleria.LightFrame.DependencyInjection.DefaultConfiguration.BuildConfiguration"/>
/// pipeline, which reads the actual environment and appsettings.json. xUnit parallelizes by
/// collection, so these tests must not run concurrently with anything else that sets
/// <c>LightFrame_*</c> variables.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class BuildConfigurationCollection
{
    private BuildConfigurationCollection()
    {
    }

    /// <summary>
    /// The name of the collection.
    /// </summary>
    public const string Name = "BuildConfiguration";
}
