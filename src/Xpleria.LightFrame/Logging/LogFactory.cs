// -------------------------------------------------------------------------------
// <copyright file="LogFactory.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Logging;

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
    public static NLog.Logger GetLogger<TClass>()
    {
        var type = typeof(TClass);
        return NLog.LogManager.GetLogger(type.FullName ?? type.AssemblyQualifiedName ?? type.Name);
    }
}