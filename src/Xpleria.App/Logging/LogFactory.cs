// -------------------------------------------------------------------------------
// <copyright file="LogFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.App.Logging;

/// <summary>
/// The default log factory class.
/// </summary>
public static class LogFactory
{
    static LogFactory()
    {
        NLogConfig.CreateDefault();
    }

    /// <summary>
    /// Gets the default logger.
    /// </summary>
    /// <typeparam name="TClass">The class for which the logger is required.</typeparam>
    /// <returns>The default logger.</returns>
    public static NLog.Logger GetLogger<TClass>() => NLog.LogManager.GetLogger(typeof(TClass).FullName);
}