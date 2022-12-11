// -------------------------------------------------------------------------------
// <copyright file="NLogConfig.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Logging
{
    using System.IO;
    using System.Reflection;
    using NLog;
    using NLog.Config;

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
        public static LogFactory CreateDefault(bool debug = false)
        {
            var nlogFilePath = Path.Combine(Constants.BaseDirectory, Constants.NLogConfigFile);
            if (!File.Exists(nlogFilePath))
            {
                using var embeddedFileStream = typeof(NLogConfig).Assembly.GetManifestResourceStream(typeof(NLogConfig).Namespace + "." + (debug ? Constants.NLogDebugConfigFile : Constants.NLogConfigFile));
                if (embeddedFileStream is null)
                {
                    throw new ApplicationException("Could not create default NLog config file. File not embedded");
                }

                using var stream = File.OpenWrite(nlogFilePath);
                embeddedFileStream.CopyTo(stream);
            }

            return new LogFactory(new XmlLoggingConfiguration(nlogFilePath));
        }
    }
}
