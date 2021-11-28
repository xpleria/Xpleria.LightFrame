// -------------------------------------------------------------------------------
// <copyright file="HttpContextExtensions.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Extensions
{
    using System.IO;
    using System.Reflection;
    using System.Threading.Tasks;
    using Microsoft.AspNetCore.Http;
    using Microsoft.Extensions.FileProviders;

    /// <summary>
    /// An extension class for the HTTP Context object.
    /// </summary>
    public static class HttpContextExtensions
    {
        /// <summary>
        /// Returns the index.html file in the given namespace from the given assembly.
        /// </summary>
        /// <param name="context">The HTTP context object.</param>
        /// <param name="assembly">The assembly in which the index.html is embedded.</param>
        /// <param name="webRootNamespace">The namespace of the index.html file.</param>
        /// <returns>An awaitable task.</returns>
        /// <exception cref="FileNotFoundException">The index.html file is not found in the given assembly and namespace.</exception>
        public static async Task ReturnIndexFile(this HttpContext context, Assembly assembly, string webRootNamespace)
        {
            if (context is null)
            {
                throw new System.ArgumentNullException(nameof(context));
            }

            var fileProvider = new EmbeddedFileProvider(assembly, webRootNamespace);
            var fileInfo = fileProvider.GetFileInfo("index.html");
            if (fileInfo is NotFoundFileInfo)
            {
                throw new FileNotFoundException($"No 'index.html' file found in the root folder. {webRootNamespace}");
            }
            else
            {
                using var reader = new StreamReader(fileInfo.CreateReadStream());
                var text = reader.ReadToEnd();
                await context.Response.WriteAsync(text).ConfigureAwait(false);
            }
        }
    }
}
