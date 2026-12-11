// -------------------------------------------------------------------------------
// <copyright file="ComponentConfigSchemaTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Tests.Fixtures;
using Xpleria.LightFrame.Web.SignalR.Hubs;
using Xunit;

/// <summary>
/// Tests optional, component-owned schema discovery and its compatibility with the legacy schema list.
/// </summary>
public sealed class ComponentConfigSchemaTests
{
    private const string ValidSchemaResource = "Xpleria.LightFrame.Tests.Schemas.valid.schema.json";

    private const string MissingSchemaResource = "Xpleria.LightFrame.Tests.Schemas.missing.schema.json";

    private const string InvalidSchemaResource = "Xpleria.LightFrame.Tests.Schemas.invalid.schema.json";

    /// <summary>
    /// A schema-less component contributes no schema entry, and an explicitly named but absent
    /// optional resource is omitted as well.
    /// </summary>
    [Fact]
    public void GetSchemaList_OmitsMissingOptionalSchema()
    {
        var schemas = ComponentConfigSchemaCatalog.GetSchemaList(
        [
            new ProbeComponentConfig(),
            new ProbeComponentConfig(MissingSchemaResource),
        ]);

        Assert.Empty(schemas);
    }

    /// <summary>
    /// A hand-authored embedded schema is returned under the settings type's stable name.
    /// </summary>
    [Fact]
    public void GetSchemaList_ReturnsEmbeddedSchemaBySettingsTypeName()
    {
        var schemas = ComponentConfigSchemaCatalog.GetSchemaList([new ProbeComponentConfig(ValidSchemaResource)]);
        var repeatedSchemas = ComponentConfigSchemaCatalog.GetSchemaList([new ProbeComponentConfig(ValidSchemaResource)]);

        Assert.Equal(typeof(ProbeSettings).FullName, Assert.Single(schemas).Key);
        Assert.Equal(schemas[typeof(ProbeSettings).FullName!], repeatedSchemas[typeof(ProbeSettings).FullName!]);
        Assert.Contains("\"$schema\"", schemas[typeof(ProbeSettings).FullName!], StringComparison.Ordinal);
    }

    /// <summary>
    /// Invalid embedded schema content fails with component and resource context.
    /// </summary>
    [Fact]
    public void GetSchemaList_InvalidSchema_FailsFastWithComponentAndResourceContext()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            ComponentConfigSchemaCatalog.GetSchemaList([new ProbeComponentConfig(InvalidSchemaResource)]));

        Assert.Contains(nameof(ProbeComponentConfig), exception.Message, StringComparison.Ordinal);
        Assert.Contains(InvalidSchemaResource, exception.Message, StringComparison.Ordinal);
        Assert.NotNull(exception.InnerException);
    }

    /// <summary>
    /// The SignalR schema endpoint merges legacy schemas with schemas declared by component metadata.
    /// </summary>
    [Fact]
    public void SettingsHub_GetSchemaList_MergesLegacyAndComponentSchemas()
    {
        var legacySchemas = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["legacy.settings"] = "{\"type\":\"object\"}",
        };
        using var provider = new ServiceCollection().BuildServiceProvider();
        var applicationContext = new TestApplicationContext(provider, legacySchemas);
        var hub = new SettingsHub(
            applicationContext,
            NullLogger<SettingsHub>.Instance,
            componentConfigs: [new ProbeComponentConfig(ValidSchemaResource)]);

        var schemas = hub.GetSchemaList();

        Assert.Equal(legacySchemas["legacy.settings"], schemas["legacy.settings"]);
        Assert.Contains(typeof(ProbeSettings).FullName!, schemas.Keys, StringComparer.Ordinal);
    }

    /// <summary>
    /// The settings UI does not receive schemas for component configs that are not user-editable.
    /// </summary>
    [Fact]
    public void SettingsHub_GetSchemaList_OmitsNonUserEditableComponentSchemas()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var applicationContext = new TestApplicationContext(provider);
        var hub = new SettingsHub(
            applicationContext,
            NullLogger<SettingsHub>.Instance,
            componentConfigs: [new ProbeComponentConfig(ValidSchemaResource, userEditable: false)]);

        var schemas = hub.GetSchemaList();

        Assert.DoesNotContain(typeof(ProbeSettings).FullName!, schemas.Keys, StringComparer.Ordinal);
    }
}
