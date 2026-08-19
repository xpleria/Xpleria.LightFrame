// -------------------------------------------------------------------------------
// <copyright file="NLogConfig.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Logging;

using NLog;
using NLog.Config;
using System.IO;
using Xpleria.LightFrame.Config;

/// <summary>
/// A static class used to create NLog config file.
/// </summary>
public static class NLogConfig
{
    /// <summary>
    /// Creates a default NLog.config file if does not exist.
    /// </summary>
    /// <param name="debug">Whether debug logs are to be printed onto the console.</param>
    /// <returns>The log factory.</returns>
    public static NLog.LogFactory CreateDefault(bool debug = false)
    {
        var nlogFilePath = Path.Combine(FixedConstants.BaseDirectory, FixedConstants.NLogConfigFile);
        if (!File.Exists(nlogFilePath))
        {
            var fileName = typeof(NLogConfig).Namespace + "." + (debug ? FixedConstants.NLogDebugConfigFile : FixedConstants.NLogConfigFile);
            using var embeddedFileStream = typeof(NLogConfig).Assembly.GetManifestResourceStream(fileName) ?? throw new ApplicationException("Could not create default NLog config file. File not embedded");
            using var stream = File.OpenWrite(nlogFilePath);
            embeddedFileStream.CopyTo(stream);
        }

        return LogManager
            .Setup()
            .LoadConfigurationFromFile(nlogFilePath)
            .LogFactory;
    }
}