// -------------------------------------------------------------------------------
// <copyright file="AssemblyResolver.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.Reflection
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using NLog;

    /// <summary>
    /// A static class used to resolve assembles.
    /// </summary>
    public static class AssemblyResolver
    {
        /// <summary>
        /// Resolves module and plugin assemblies and their dependencies.
        /// </summary>
        /// <param name="sender">The sender object.</param>
        /// <param name="args">The event arguments.</param>
        /// <returns>Returns the assembly if resolved, null otherwise.</returns>
        public static Assembly? ComponentResolver(object? sender, ResolveEventArgs args)
        {
            if (args is null || args.Name is null)
            {
                return null;
            }

            var logger = LogManager.GetLogger(typeof(AssemblyResolver).FullName);

            // TODO: Recursive scan in all sub folders
            // TODO: Make platform independant
            var packageName = args.Name.Split(',')[0];
            var fileName = packageName + ".dll";

            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory ?? "./";

            foreach (var file in GetFiles(baseDirectory))
            {
                if (file.EndsWith(@$"\{fileName}"))
                {
                    return Assembly.LoadFile(file);
                }
            }

            if (File.Exists(baseDirectory + fileName))
            {
                return Assembly.LoadFile(baseDirectory + fileName);
            }
            else if (File.Exists(baseDirectory + Constants.ModulesFolderPath + "\\" + fileName))
            {
                return Assembly.LoadFile(baseDirectory + Constants.ModulesFolderPath + "\\" + fileName);
            }
            else if (File.Exists(baseDirectory + Constants.ModulesFolderPath + "\\" + "Dependencies" + "\\" + fileName))
            {
                return Assembly.LoadFile(baseDirectory + Constants.ModulesFolderPath + "\\" + "Dependencies" + "\\" + fileName);
            }
            else if (!fileName.StartsWith("System", StringComparison.InvariantCulture))
            {
                try
                {
                    var files = Directory.GetFiles($"{baseDirectory}{Constants.ModulesFolderPath}", fileName, SearchOption.AllDirectories);

                    if (files.Length != 0)
                    {
                        foreach (var file in files)
                        {
                            if (AssemblyName.GetAssemblyName(file).Name == packageName)
                            {
                                return Assembly.LoadFile(file);
                            }
                        }
                    }

                    var userDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    if (fileName.EndsWith(".resources.dll", StringComparison.InvariantCulture) || !Directory.Exists($"{userDirectory}\\.nuget\\packages\\{packageName}"))
                    {
                        return null;
                    }

                    files = Directory.GetFiles($"{userDirectory}\\.nuget\\packages\\{packageName}", "*.dll", SearchOption.AllDirectories);

                    if (files.Length != 0)
                    {
                        foreach (var file in files)
                        {
                            if (AssemblyName.GetAssemblyName(file).FullName == args.Name)
                            {
                                var destination = $"{baseDirectory}{Constants.ModulesFolderPath}\\Dependencies\\{fileName}";
                                File.Copy(file, destination);
                                return Assembly.LoadFile(destination);
                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    logger.Error(e, e.Message);
                    throw;
                }
            }

            logger.Error($"Error: {fileName} assembly not found.");
            return null;
        }

        /// <summary>
        /// Gets an enumerable of all files for the given path.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>An enumerable of all files for the given path.</returns>
        public static IEnumerable<string> GetFiles(string path)
        {
            var queue = new Queue<string>();
            queue.Enqueue(path);
            while (queue.Count > 0)
            {
                path = queue.Dequeue();
                try
                {
                    foreach (var subDir in Directory.GetDirectories(path))
                    {
                        queue.Enqueue(subDir);
                    }
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex);
                }

#pragma warning disable SA1011 // Closing square brackets should be spaced correctly
                string[]? files = null;
#pragma warning restore SA1011 // Closing square brackets should be spaced correctly
                try
                {
                    files = Directory.GetFiles(path);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex);
                }

                if (files != null)
                {
                    for (var i = 0; i < files.Length; i++)
                    {
                        yield return files[i];
                    }
                }
            }
        }
    }
}
