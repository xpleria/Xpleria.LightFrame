// -------------------------------------------------------------------------------
// <copyright file="EmptyJsonConfig.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Config
{
    using System.Reflection;

    /// <summary>
    /// The abstract class for application JSON config.
    /// </summary>
    public class EmptyJsonConfig : JsonConfig, IJsonConfig
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="EmptyJsonConfig"/> class.
        /// </summary>
        public EmptyJsonConfig()
            : base()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="EmptyJsonConfig"/> class.
        /// </summary>
        /// <param name="schemaFileName">The fully qualified name of the file that contains the schema.
        /// It is assumed that the file is embedded in the same assembly as the derived class of
        /// <see cref="EmptyJsonConfig"/>.</param>
        public EmptyJsonConfig(string schemaFileName)
            : base(schemaFileName)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="EmptyJsonConfig"/> class.
        /// </summary>
        /// <param name="fileName">The fully qualified name of the file that contains the schema.
        /// It is assumed that the file is embedded in the given assembly.</param>
        /// <param name="assembly">The assembly in which the config file is embedded.</param>
        public EmptyJsonConfig(string fileName, Assembly assembly)
            : base (fileName, assembly)
        {
        }
    }
}
