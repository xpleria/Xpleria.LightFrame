// -------------------------------------------------------------------------------
// <copyright file="BaseModule`1.cs" company="Xpleria.com">
//   Copyright (c) 2024 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// The base class for a module with feature components and no specialized plugins.
/// </summary>
/// <typeparam name="TComponent">The interface to be implemented by the module's components.</typeparam>
public abstract class BaseModule<TComponent>(string moduleName, IServiceProvider applicationServiceProvider, ILogger<BaseModule<TComponent>> logger)
    : BaseModule(moduleName, applicationServiceProvider, logger), IModule<TComponent>
    where TComponent : IComponent
{
    /// <summary>
    /// Gets the list of components that weren't loaded due to conflicts.
    /// </summary>
    protected IList<TComponent> ConflictedComponentsList { get; private set; } = [];

    /// <summary>
    /// Gets the list of components that failed to load.
    /// </summary>
    protected IList<TComponent> FailedComponentsList { get; private set; } = [];

    /// <summary>
    /// Gets the list of loaded feature components.
    /// </summary>
    protected IList<TComponent> LoadedComponentsList { get; } = [];

    /// <summary>
    /// Gets the list of components that were scanned.
    /// </summary>
    protected IList<TComponent> ScannedComponentsList { get; } = [];

    /// <inheritdoc/>
    public IList<TComponent> GetLoadedComponents() => [.. this.LoadedComponentsList.OfType<TComponent>()];

    /// <inheritdoc/>
    public async override Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
        await base.ShutdownAsync(cancellationToken);

        foreach (var component in this.LoadedComponentsList.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await component.ShutdownAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when shutting down component '{name}': {message}", component.Name, e.Message);
                }

                this.LoadedComponentsList.Remove(component);
                this.FailedComponentsList.Add(component);
            }
        }
    }

    /// <summary>
    /// Override this method to configure the components.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="component">A component of the module.</param>
    protected virtual void ConfigureComponent(IServiceCollection services, TComponent component)
    {
    }

    /// <summary>
    /// Configures AutoMapper, Logging and configure Plugin services using
    /// <see cref="IPlugin.ConfigureServices(IServiceCollection)"/>.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    protected override void ConfigureBaseServices(IServiceCollection services)
    {
        base.ConfigureBaseServices(services);

        if (this.Logger.IsEnabled(LogLevel.Information))
        {
            this.Logger.LogInformation("Loaded components count: {count}", this.LoadedComponentsList.Count);
        }

        foreach (var component in this.LoadedComponentsList.ToList())
        {
            try
            {
                this.ConfigureComponent(services, component);
                component.ConfigureServices(services);
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when configuring service collection in component '{name}': {message}", component.Name, e.Message);
                }

                this.LoadedComponentsList.Remove(component);
                this.FailedComponentsList.Add(component);
                throw;
            }
        }
    }

    /// <summary>
    /// Asynchronously initializes each loaded feature component.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation between components.</param>
    /// <returns>A task that completes once every loaded component has been initialized.</returns>
    protected virtual async Task InitComponentsAsync(CancellationToken cancellationToken = default)
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Initialising Components of Module: {name}", this.Name);
        }

        foreach (var component in this.LoadedComponentsList.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await component.InitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when initialising component '{name}': {message}", component.Name, e.Message);
                }

                this.LoadedComponentsList.Remove(component);
                this.FailedComponentsList.Add(component);
            }
        }
    }

    /// <summary>
    /// Returns the list of conflicting components.
    /// </summary>
    /// <param name="component">The component to be checked.</param>
    /// <returns>The list of conflicting components.</returns>
    protected virtual IEnumerable<TComponent> IsComponentConflicted(TComponent component) => [];

    /// <summary>
    /// Loads all the components associated with the module.
    /// </summary>
    protected void LoadAllComponents()
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" ==== Loading Components for: {name} ==== ", this.Name);
        }

        ((List<TComponent>)this.ScannedComponentsList).AddRange(this.ApplicationContext.ServiceProvider.GetServices<IComponent>().OfType<TComponent>());
        foreach (var component in this.ScannedComponentsList)
        {
            this.SetUpComponent(component);
        }
    }

    /// <summary>
    /// Override this method for post-initialization work.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns>A task that completes once post-initialization work has finished.</returns>
    protected virtual Task OnInitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>
    /// Enables the component and adds it to the list of loaded components.
    /// </summary>
    /// <param name="component">The component to be set up.</param>
    protected void SetUpComponent(TComponent component)
    {
        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Setting up component: {name}", component.Name);
        }

        try
        {
            this.LoadedComponentsList.Add(component);
        }
        catch (Exception e)
        {
            this.FailedComponentsList.Add(component);
            if (this.Logger.IsEnabled(LogLevel.Error))
            {
                this.Logger.LogError(e, "An exception occurred when setting up user interface of '{name}': {message}", component.Name, e.Message);
            }

            throw;
        }
    }

    /// <summary>
    /// Sets the module service provider on each loaded feature component.
    /// </summary>
    protected virtual void SetComponentServiceProviders()
    {
        if (this.ServiceProvider is null)
        {
            throw new InvalidOperationException("Cannot set service provider in components if service provider is null.");
        }

        if (this.Logger.IsEnabled(LogLevel.Trace))
        {
            this.Logger.LogTrace(" -- Setting service provider Components of Module: {name}", this.Name);
        }

        foreach (var component in this.LoadedComponentsList.ToList())
        {
            try
            {
                component.SetServiceProvider(this.ServiceProvider);
            }
            catch (Exception e)
            {
                if (this.Logger.IsEnabled(LogLevel.Error))
                {
                    this.Logger.LogError(e, "An exception occurred when setting the service provider of component '{name}': {message}", component.Name, e.Message);
                }

                this.LoadedComponentsList.Remove(component);
            }
        }
    }
}
