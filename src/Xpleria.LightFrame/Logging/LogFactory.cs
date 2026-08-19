// -------------------------------------------------------------------------------
// <copyright file="LogFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Logging;

using Microsoft.Extensions.Logging;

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

    private static ILoggerFactory CreateFactory() => LoggerFactory.Create(builder =>
    {
        builder.SetMinimumLevel(LogLevel.Trace);

        if (LightFrameLogging.Configure is null)
        {
            builder.AddSimpleConsole(o =>
            {
                o.SingleLine = true;
                o.TimestampFormat = "HH:mm:ss ";
            });
        }
        else
        {
            LightFrameLogging.Configure(builder);
        }
    });
}