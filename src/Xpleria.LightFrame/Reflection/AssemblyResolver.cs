// -------------------------------------------------------------------------------
// <copyright file="AssemblyResolver.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Reflection;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Xpleria.LightFrame;
using Xpleria.LightFrame.Logging;

/// <summary>
/// A static class used to resolve assembles.
/// </summary>
public static class AssemblyResolver
{
    /// <summary>
    /// Gets or sets the framework paths for assembly resolution. Should be set during application startup.
    /// </summary>
    public static ILightFramePaths? Paths { get; set; }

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

        // TODO: Recursive scan in all sub folders
        // TODO: Make platform independent
        var packageName = args.Name.Split(',')[0];
        var fileName = packageName + ".dll";

        var type = typeof(AssemblyResolver);
        var logger = LogFactory.GetLogger(type.FullName ?? type.AssemblyQualifiedName ?? type.Name);

        var paths = Paths ?? new LightFramePaths(new ConfigurationBuilder().Build());

        foreach (var file in GetFiles(AppContext.BaseDirectory))
        {
            if (file.EndsWith($"{Path.DirectorySeparatorChar}{fileName}"))
            {
                return Assembly.LoadFile(file);
            }
        }

        if (File.Exists(Path.Combine(AppContext.BaseDirectory, fileName)))
        {
            return Assembly.LoadFile(Path.Combine(AppContext.BaseDirectory, fileName));
        }
        else if (File.Exists(Path.Combine(paths.ModulesFolderPath, fileName)))
        {
            return Assembly.LoadFile(Path.Combine(paths.ModulesFolderPath, fileName));
        }
        else if (File.Exists(Path.Combine(paths.ModulesFolderPath, paths.DependenciesFolderName, fileName)))
        {
            return Assembly.LoadFile(Path.Combine(paths.ModulesFolderPath, paths.DependenciesFolderName, fileName));
        }
        else if (!fileName.StartsWith("System", StringComparison.InvariantCulture))
        {
            try
            {
                var files = Directory.Exists(paths.ModulesFolderPath) ? Directory.GetFiles(paths.ModulesFolderPath, fileName, SearchOption.AllDirectories) : [];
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

#if DEBUG
                var userDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                var userPackagesFolder = Path.Combine(userDirectory, ".nuget", "packages", packageName);
                if (fileName.EndsWith(".resources.dll", StringComparison.InvariantCulture) || !Directory.Exists(userPackagesFolder))
                {
                    return null;
                }

                files = Directory.GetFiles(userPackagesFolder, "*.dll", SearchOption.AllDirectories);

                if (files.Length != 0)
                {
                    foreach (var file in files)
                    {
                        if (AssemblyName.GetAssemblyName(file).FullName == args.Name)
                        {
                            var destination = Path.Combine(paths.ModulesFolderPath, paths.DependenciesFolderName, fileName);
                            File.Copy(file, destination);
                            return Assembly.LoadFile(destination);
                        }
                    }
                }
#endif
            }
            catch (Exception e)
            {
                logger.LogError(e, "{message}", e.Message);
                throw;
            }
        }

        logger.LogError("Error: {fileName} assembly not found.", fileName);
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

            string[]? files = null;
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