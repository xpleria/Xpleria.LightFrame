// -------------------------------------------------------------------------------
// <copyright file="LogFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Logging;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xpleria.LightFrame.Diagnostics;

/// <summary>
/// The default, DI-independent log factory used for bootstrap logging
/// (i.e. logging that must happen before the service provider is built).
/// </summary>
public static class LogFactory
{
    private static readonly Lazy<ILoggerFactory> LazyFactory = new(CreateFactory);

    /// <summary>
    /// Gets the bootstrap <see cref="ILoggerFactory"/>. Configured once via
    /// <see cref="LightFrameLogging.Configure"/>; falls back to console logging.
    /// </summary>
    public static ILoggerFactory Instance => LazyFactory.Value;

    /// <summary>
    /// Gets a logger for the given type.
    /// </summary>
    /// <typeparam name="TClass">The class for which the logger is required.</typeparam>
    /// <returns>The logger for the given type.</returns>
    public static ILogger GetLogger<TClass>() => Instance.CreateLogger(typeof(TClass).FullName ?? typeof(TClass).Name);

    /// <summary>
    /// Gets a logger for the given category name.
    /// </summary>
    /// <param name="categoryName">The logger category name.</param>
    /// <returns>The logger for the given category name.</returns>
    public static ILogger GetLogger(string categoryName) => Instance.CreateLogger(categoryName);

    /// <summary>
    /// Gets a logger for the given type from the supplied provider's
    /// <see cref="ILoggerFactory"/>, falling back to the bootstrap factory when the provider
    /// does not supply one. Prefer this over the bootstrap overload once a provider exists.
    /// </summary>
    /// <typeparam name="TClass">The class for which the logger is required.</typeparam>
    /// <param name="serviceProvider">The service provider to resolve the factory from.</param>
    /// <returns>The logger for the given type.</returns>
    public static ILogger GetLogger<TClass>(IServiceProvider serviceProvider)
        => GetFactory(serviceProvider).CreateLogger(typeof(TClass).FullName ?? typeof(TClass).Name);

    /// <summary>
    /// Gets a logger for the given category name from the supplied provider's
    /// <see cref="ILoggerFactory"/>, falling back to the bootstrap factory when the provider
    /// does not supply one.
    /// </summary>
    /// <param name="categoryName">The logger category name.</param>
    /// <param name="serviceProvider">The service provider to resolve the factory from.</param>
    /// <returns>The logger for the given category name.</returns>
    public static ILogger GetLogger(string categoryName, IServiceProvider serviceProvider)
        => GetFactory(serviceProvider).CreateLogger(categoryName);

    private static ILoggerFactory GetFactory(IServiceProvider? serviceProvider)
        => serviceProvider?.GetService<ILoggerFactory>() ?? Instance;

    private static ILoggerFactory CreateFactory() => LoggerFactory.Create(builder =>
    {
        // The bootstrap path runs before any provider exists, so it is the one logging
        // operation that can never be observed from the container: the span is raised here.
        using var activity = LightFrameDiagnostics.Logging.StartActivity("logging.bootstrap-factory");

        // No Trace-everything default: the bootstrap logger uses the logging default
        // (Information) and the provider hook, if set, can raise specific categories.
        builder.SetMinimumLevel(LogLevel.Information);

        // The static hook is obsolete but still honoured for the bootstrap path.
#pragma warning disable CS0618
        var configure = LightFrameLogging.Configure;
#pragma warning restore CS0618

        if (configure is null)
        {
            builder.AddSimpleConsole(o =>
            {
                o.SingleLine = true;
                o.TimestampFormat = "HH:mm:ss ";
            });
        }
        else
        {
            configure(builder);
        }
    });
}