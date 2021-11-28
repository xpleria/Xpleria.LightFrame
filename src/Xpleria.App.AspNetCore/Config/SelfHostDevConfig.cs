// -------------------------------------------------------------------------------
// <copyright file="SelfHostDevConfig.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Config
{
    using System.Reflection;
    using Xpleria.App.Config;

    /// <summary>
    /// The base class for an application dev config.
    /// </summary>
    public class SelfHostDevConfig : EmptyJsonConfig, ISelfHostDevConfig
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="SelfHostDevConfig"/> class.
        /// </summary>
        public SelfHostDevConfig()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="SelfHostDevConfig"/> class.
        /// </summary>
        /// <param name="schemaFileName">The fully qualified name of the file that contains the schema.
        /// It is assumed that the file is embedded in the same assembly as the derived class of
        /// <see cref="EmptyJsonConfig"/>.</param>
        public SelfHostDevConfig(string schemaFileName)
            : base(schemaFileName)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="SelfHostDevConfig"/> class.
        /// </summary>
        /// <param name="schemaFileName">The fully qualified name of the file that contains the schema.
        /// It is assumed that the file is embedded in the given assembly.</param>
        /// <param name="assembly">The assembly in which the config file is embedded.</param>
        public SelfHostDevConfig(string schemaFileName, Assembly assembly)
            : base(schemaFileName, assembly)
        {
        }

        /// <summary>
        /// Gets or sets the IP Address to be used for the ASP .Net Core host.
        /// </summary>
        public string IpAddress { get; set; } = "127.0.0.1";

        /// <summary>
        /// Gets or sets the Port number to be used for the ASP .Net Core host.
        /// </summary>
        public int Port { get; set; } = 7230;
    }
}
