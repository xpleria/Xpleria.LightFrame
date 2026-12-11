// -------------------------------------------------------------------------------
// <copyright file="AssemblyLoadContextTests.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Tests;

using System;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;
using Xpleria.LightFrame.Configuration;
using Xpleria.LightFrame.Reflection;
using Xunit;

/// <summary>
/// Tests for the Phase 3 load-context seam: base-directory assemblies load into the default
/// context exactly as before, module-folder assemblies load into a folder-scoped collectible
/// <see cref="ModuleLoadContext"/> (one context per directory), and the context defers contract
/// assemblies to the host.
/// </summary>
public sealed class AssemblyLoadContextTests : IDisposable
{
    private readonly string root;

    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="AssemblyLoadContextTests"/> class, creating a
    /// throwaway temp tree for each test.
    /// </summary>
    public AssemblyLoadContextTests()
    {
        this.root = Path.Combine(Path.GetTempPath(), "lf-alc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.root);
    }

    /// <summary>
    /// Tests that a base-directory assembly loads into the default load context, exactly as the
    /// pre-P3 scanner did: the returned instance IS the running assembly. A collectible-context
    /// load of the same file would be a second instance at the same location, which a location
    /// comparison cannot tell apart — the identity check can.
    /// </summary>
    [Fact]
    public void LoadFrom_BaseDirectory_LoadsIntoDefaultContext()
    {
        var location = typeof(AssemblyLoadContextTests).Assembly.Location;

        var assembly = DefaultAssemblySource.Instance.LoadFrom(location);

        Assert.Same(typeof(AssemblyLoadContextTests).Assembly, assembly);
    }

    /// <summary>
    /// Tests that a module-folder assembly loads through a scoped context (a fresh copy at its
    /// own path, not the already-loaded instance) and that its contract types are unified with
    /// the host — the copy's <c>IModule</c> implementers are assignable to the host's contract.
    /// </summary>
    [Fact]
    public void LoadFrom_ModuleFolder_LoadsIntoScopedContext_WithUnifiedContracts()
    {
        // Arrange: a copy of the test assembly (which carries the probe types) in a Modules tree.
        var alphaFolder = Directory.CreateDirectory(Path.Combine(this.root, "Modules", "Alpha"));
        var copy = CopyAssembly(typeof(AssemblyLoadContextTests).Assembly, alphaFolder.FullName, "Alpha.dll");

        // Act
        var assembly = DefaultAssemblySource.Instance.LoadFrom(copy);

        // Assert: the instance came from the scoped context (its location is the copy), and the
        // contracts it implements are the host's Type objects — without unification the
        // IsAssignableFrom check would fail and registration would silently find nothing.
        Assert.Equal(copy, assembly.Location, ignoreCase: true);

        var probeModule = assembly.GetType("Xpleria.LightFrame.Tests.Fixtures.ProbeModule", throwOnError: true)!;
        Assert.True(typeof(Xpleria.LightFrame.IModule).IsAssignableFrom(probeModule));
    }

    /// <summary>
    /// Tests that the load context is reused per directory: loading a second assembly from the
    /// same folder (same assembly identity) returns the already-loaded instance from that
    /// folder's context, not a second load from the new path.
    /// </summary>
    [Fact]
    public void LoadFrom_SameFolder_ReusesScopedContext()
    {
        var alphaFolder = Directory.CreateDirectory(Path.Combine(this.root, "Modules", "Alpha"));
        var copyA = CopyAssembly(typeof(AssemblyLoadContextTests).Assembly, alphaFolder.FullName, "A.dll");
        _ = CopyAssembly(typeof(AssemblyLoadContextTests).Assembly, alphaFolder.FullName, "B.dll");

        var first = DefaultAssemblySource.Instance.LoadFrom(copyA);
        var second = DefaultAssemblySource.Instance.LoadFrom(Path.Combine(alphaFolder.FullName, "B.dll"));

        Assert.Same(first, second);
    }

    /// <summary>
    /// Tests that the context defers contract assemblies to the host: the shared-name set returns
    /// <see langword="null"/> so the default context satisfies the bind — never a private copy.
    /// </summary>
    [Fact]
    public void ModuleLoadContext_DefersContractAssembliesToHost()
    {
        var context = new TestableModuleLoadContext(Path.Combine(this.root, "Modules", "Alpha"));

        Assert.Null(context.ExposeLoad(new AssemblyName("Xpleria.LightFrame")));
        Assert.Null(context.ExposeLoad(new AssemblyName("Xpleria.LightFrame.Abstractions")));
        Assert.Null(context.ExposeLoad(new AssemblyName("Microsoft.Extensions.DependencyInjection.Abstractions")));
        Assert.Null(context.ExposeLoad(new AssemblyName("Microsoft.Extensions.Logging.Abstractions")));
        Assert.Null(context.ExposeLoad(new AssemblyName("Microsoft.Extensions.Options")));
    }

    /// <summary>
    /// Tests that the context resolves an assembly it does not already have from the module's
    /// Dependencies folder, verifying the file's identity and loading it into the module context
    /// — the scoped replacement for the old global <c>AppDomain.AssemblyResolve</c> hook.
    /// </summary>
    /// <remarks>
    /// The direct probe assertion pins the folder-level helper; a separate fixture-backed test
    /// drives the real entry-assembly load and CLR dependency request through the complete chain.
    /// </remarks>
    [Fact]
    public void ModuleLoadContext_ProbesDependenciesFolder()
    {
        // Arrange: a real assembly (the test assembly's file) copied into Dependencies.
        var moduleFolder = Directory.CreateDirectory(Path.Combine(this.root, "Modules", "Alpha"));
        var dependenciesFolder = Path.Combine(moduleFolder.FullName, "Dependencies");
        var simpleName = typeof(AssemblyLoadContextTests).Assembly.GetName().Name!;
        var copy = CopyAssembly(typeof(AssemblyLoadContextTests).Assembly, dependenciesFolder, simpleName + ".dll");

        var context = new TestableModuleLoadContext(moduleFolder.FullName);

        // Act
        var resolved = context.ExposeProbe(dependenciesFolder, simpleName);

        // Assert: resolved from the Dependencies copy, loaded into THIS context.
        Assert.NotNull(resolved);
        Assert.Equal(copy, resolved.Location, ignoreCase: true);
    }

    /// <summary>
    /// Tests that an entry assembly loaded through the production assembly source resolves its
    /// private dependency from the module's Dependencies folder through the actual CLR Load chain.
    /// </summary>
    [Fact]
    public void ModuleLoadContext_LoadFromEntryAssembly_ResolvesDependencyThroughLoadChain()
    {
        var fixtureFolder = Path.Combine(AppContext.BaseDirectory, "AssemblyLoadContextFixtures");
        var entrySource = Path.Combine(fixtureFolder, "LightFrame.ALCFixture.Entry.dll");
        var dependencySource = Path.Combine(fixtureFolder, "LightFrame.ALCFixture.Dependency.dll");
        Assert.True(File.Exists(entrySource), "The isolated entry fixture must be copied to the test output.");
        Assert.True(File.Exists(dependencySource), "The isolated dependency fixture must be copied to the test output.");

        var moduleFolder = Directory.CreateDirectory(Path.Combine(this.root, "Modules", "DependencyProbe")).FullName;
        var dependenciesFolder = Directory.CreateDirectory(Path.Combine(moduleFolder, "Dependencies")).FullName;
        var entryCopy = Path.Combine(moduleFolder, Path.GetFileName(entrySource));
        var dependencyCopy = Path.Combine(dependenciesFolder, Path.GetFileName(dependencySource));
        File.Copy(entrySource, entryCopy);
        File.Copy(dependencySource, dependencyCopy);

        var dependencyName = "LightFrame.ALCFixture.Dependency";
        Assert.DoesNotContain(AssemblyLoadContext.Default.Assemblies, assembly =>
            string.Equals(assembly.GetName().Name, dependencyName, StringComparison.Ordinal));

        // Loading the entry assembly creates the production ModuleLoadContext. Invoking its method
        // forces the CLR to request the unique dependency through that context's Load override.
        var entry = DefaultAssemblySource.Instance.LoadFrom(entryCopy);
        var entryType = entry.GetType("Xpleria.LightFrame.ALCFixture.Entry.ModuleEntry", throwOnError: true)!;
        var getValue = entryType.GetMethod("GetDependencyValue", BindingFlags.Public | BindingFlags.Static)!;
        Assert.Equal("resolved-through-module-dependencies", getValue.Invoke(null, null));

        var getDependencyAssembly = entryType.GetMethod("GetDependencyAssembly", BindingFlags.Public | BindingFlags.Static)!;
        var dependencyAssembly = (Assembly)getDependencyAssembly.Invoke(null, null)!;
        Assert.Equal(dependencyCopy, dependencyAssembly.Location, ignoreCase: true);

        var entryContext = AssemblyLoadContext.GetLoadContext(entry);
        Assert.NotNull(entryContext);
        Assert.NotSame(AssemblyLoadContext.Default, entryContext);
        Assert.Same(entryContext, AssemblyLoadContext.GetLoadContext(dependencyAssembly));
        Assert.Contains(dependencyAssembly, entryContext.Assemblies);
    }

    /// <summary>
    /// Tests that a dependency that exists nowhere resolves to <see langword="null"/> instead of
    /// throwing — the context's last-chance probing gives up quietly and the bind fails upstream
    /// with the runtime's own error.
    /// </summary>
    [Fact]
    public void ModuleLoadContext_MissingDependency_ReturnsNull()
    {
        var context = new TestableModuleLoadContext(Path.Combine(this.root, "Modules", "Alpha"));

        Assert.Null(context.ExposeLoad(new AssemblyName("Zeta.DoesNotExist.Assembly")));
    }

    /// <summary>
    /// Tests that step 2 of the resolution chain ignores copies loaded into <b>other</b> modules'
    /// collectible contexts: a foreign context's copy of a dependency stays that module's private
    /// copy, and this context gets the default-context (host) instance instead.
    /// </summary>
    [Fact]
    public void ModuleLoadContext_IgnoresForeignContextCopy_UsesDefaultCopy()
    {
        // Arrange: a non-contract assembly the default context has already loaded, copied and
        // loaded into a foreign collectible context — what another module's private dependency
        // looks like once that module is loaded.
        var foreignFolder = Directory.CreateDirectory(Path.Combine(this.root, "foreign"));
        var copy = CopyAssembly(typeof(ConfigRoot).Assembly, foreignFolder.FullName, "Xpleria.LightFrame.Configuration.dll");
        var foreign = new AssemblyLoadContext("lf-alc-tests-foreign", isCollectible: true);
        var foreignCopy = foreign.LoadFromAssemblyPath(copy);

        var moduleFolder = Directory.CreateDirectory(Path.Combine(this.root, "Modules", "Alpha"));
        var context = new TestableModuleLoadContext(moduleFolder.FullName);

        // Act
        var resolved = context.ExposeLoad(new AssemblyName("Xpleria.LightFrame.Configuration"));
        foreign.Unload();

        // Assert: the foreign copy was not handed out; the host's default-context copy was.
        Assert.NotNull(resolved);
        Assert.NotSame(foreignCopy, resolved);
        Assert.Equal(AssemblyLoadContext.Default, AssemblyLoadContext.GetLoadContext(resolved));
    }

    /// <summary>
    /// Tests the unification policy for a dependency the host already ships: even when the
    /// module ships its own copy, the host's default-context copy wins — module-private
    /// resolution applies only to dependencies the host does not have. Decided in review round 2
    /// (default-first, then the module's own folders); this is the policy proof, not a
    /// negotiable detail. On net9+ the module-folder copy is a GENUINELY different version
    /// (compiled at runtime with System.Reflection.Emit.PersistedAssemblyBuilder, the doc 8.F
    /// fixture policy); net8 has no persisted-emit API and pins the identity shape.
    /// </summary>
#if NET9_0_OR_GREATER
    [Fact]
    public void ModuleLoadContext_HostShippedDependency_UnifiesWithHostCopy_EvenWithVersionSkew()
    {
        var moduleFolder = Directory.CreateDirectory(Path.Combine(this.root, "Modules", "Alpha"));
        var skewPath = Path.Combine(moduleFolder.FullName, "Xpleria.LightFrame.Configuration.dll");
        var skewBuilder = new PersistedAssemblyBuilder(
            new AssemblyName("Xpleria.LightFrame.Configuration") { Version = new Version(9, 9, 9, 9) },
            typeof(object).Assembly);
        var skewModule = skewBuilder.DefineDynamicModule("SkewModule");
        var marker = skewModule.DefineType("SkewMarker", TypeAttributes.Public | TypeAttributes.Class);
        marker.CreateType();
        skewBuilder.Save(skewPath);
        Assert.True(File.Exists(skewPath), "The skew fixture assembly must compile.");

        var context = new TestableModuleLoadContext(moduleFolder.FullName);

        // Act
        var resolved = context.ExposeLoad(new AssemblyName("Xpleria.LightFrame.Configuration"));

        // Assert: the host's copy, not the module-folder copy.
        Assert.NotNull(resolved);
        Assert.Same(typeof(ConfigRoot).Assembly, resolved);
        Assert.Equal(AssemblyLoadContext.Default, AssemblyLoadContext.GetLoadContext(resolved));
    }
#else
    [Fact]
    public void ModuleLoadContext_HostShippedDependency_UnifiesWithHostCopy()
    {
        var moduleFolder = Directory.CreateDirectory(Path.Combine(this.root, "Modules", "Alpha"));
        var simpleName = typeof(ConfigRoot).Assembly.GetName().Name!;
        _ = CopyAssembly(typeof(ConfigRoot).Assembly, moduleFolder.FullName, simpleName + ".dll");

        var context = new TestableModuleLoadContext(moduleFolder.FullName);

        // Act
        var resolved = context.ExposeLoad(new AssemblyName(simpleName));

        // Assert: the host's copy, not the module-folder copy.
        Assert.NotNull(resolved);
        Assert.Same(typeof(ConfigRoot).Assembly, resolved);
        Assert.Equal(AssemblyLoadContext.Default, AssemblyLoadContext.GetLoadContext(resolved));
    }
#endif

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Copies an assembly file to the given folder under the given name and returns the new path.
    /// </summary>
    /// <param name="assembly">The assembly whose file to copy.</param>
    /// <param name="folder">The destination folder (created if missing).</param>
    /// <param name="fileName">The destination file name.</param>
    /// <returns>The full path of the copy.</returns>
    private static string CopyAssembly(Assembly assembly, string folder, string fileName)
    {
        Directory.CreateDirectory(folder);
        var destination = Path.Combine(folder, fileName);
        File.Copy(assembly.Location, destination, overwrite: true);
        return destination;
    }

    /// <summary>
    /// Removes the temp tree.
    /// </summary>
    /// <param name="disposing">Whether the object is being disposed.</param>
    private void Dispose(bool disposing)
    {
        if (this.disposed)
        {
            return;
        }

        if (disposing)
        {
            try
            {
                if (Directory.Exists(this.root))
                {
                    Directory.Delete(this.root, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A load context still holds a copied assembly file open (until it is collected
                // or Unload()ed). Best-effort cleanup — leak the temp tree rather than fail.
            }
        }

        this.disposed = true;
    }

    /// <summary>
    /// Exposes the protected <see cref="AssemblyLoadContext.Load"/> for tests.
    /// </summary>
    private sealed class TestableModuleLoadContext(string moduleFolder) : ModuleLoadContext(moduleFolder)
    {
        /// <summary>
        /// Exposes the protected <see cref="AssemblyLoadContext.Load"/> for tests.
        /// </summary>
        /// <param name="assemblyName">The name to resolve.</param>
        /// <returns>The resolved assembly, or <see langword="null"/>.</returns>
        public Assembly? ExposeLoad(AssemblyName assemblyName) => this.Load(assemblyName);

        /// <summary>
        /// Exposes the internal <see cref="ModuleLoadContext.ProbeFolder"/> for tests.
        /// </summary>
        /// <param name="folder">The folder to probe.</param>
        /// <param name="simpleName">The simple name to look for.</param>
        /// <returns>The resolved assembly, or <see langword="null"/>.</returns>
        public Assembly? ExposeProbe(string folder, string simpleName) => this.ProbeFolder(folder, simpleName);
    }
}
