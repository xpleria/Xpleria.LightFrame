// -------------------------------------------------------------------------------
// <copyright file="MvcRouteMapping.cs" company="Xpleria.com">
//   Copyright (c) 2021 Xpleria.com. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------
namespace Xpleria.App.AspNetCore.Mvc
{
    using System;
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Routing;

    /// <summary>
    /// The class that holds MVC routing information.
    /// </summary>
    public class MvcRouteMapping : IMvcRouteMapping
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="MvcRouteMapping"/> class.
        /// </summary>
        /// <param name="name">The name of the route.</param>
        /// <param name="defaults">An object that contains default values for route parameters. The object's properties
        /// represent the names and values of the default values.</param>
        /// <param name="template">The URL pattern of the route.</param>
        public MvcRouteMapping(string name, object defaults, string template)
        {
            this.Name = name;
            this.Defaults = defaults;
            this.Template = template;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="MvcRouteMapping"/> class.
        /// </summary>
        /// <param name="name">The name of the route.</param>
        /// <param name="defaults">An object that contains default values for route parameters. The object's properties
        /// represent the names and values of the default values.</param>
        /// <param name="template">The URL pattern of the route.</param>
        /// <param name="constraints">An object that contains constraints for the route. The object's properties represent
        /// the names and values of the constraints.</param>
        public MvcRouteMapping(string name, object defaults, string template, object constraints)
        {
            this.Name = name;
            this.Defaults = defaults;
            this.Template = template;
            this.Constraints = constraints;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="MvcRouteMapping"/> class.
        /// </summary>
        /// <param name="name">The name of the route.</param>
        /// <param name="controller">The default controller of the route.</param>
        /// <param name="action">The default action of the route.</param>
        /// <param name="template">The URL pattern of the route.</param>
        public MvcRouteMapping(string name, string controller, string action, string template)
        {
            this.Name = name;
            this.Defaults = new { controller, action };
            this.Template = template;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="MvcRouteMapping"/> class.
        /// </summary>
        /// <param name="name">The name of the route.</param>
        /// <param name="controller">The default controller of the route.</param>
        /// <param name="action">The default action of the route.</param>
        /// <param name="template">The URL pattern of the route.</param>
        /// <param name="constraints">An object that contains constraints for the route. The object's properties represent
        /// the names and values of the constraints.</param>
        public MvcRouteMapping(string name, string controller, string action, string template, object constraints)
        {
            this.Name = name;
            this.Defaults = new { controller, action };
            this.Template = template;
            this.Constraints = constraints;
        }

        /// <summary>
        /// Gets the name of the route.
        /// </summary>
        protected string Name { get; }

        /// <summary>
        /// Gets the defaults for the route. An object that contains default values for route parameters.
        /// The object's properties represent the names and values of the default values.
        /// </summary>
        protected object Defaults { get; }

        /// <summary>
        /// Gets the template of the route.
        /// </summary>
        protected string Template { get; }

        /// <summary>
        /// Gets the constraints for the route. An object that contains constraints for the route.
        /// The object's properties represent the names and values of the constraints.
        /// </summary>
        protected object? Constraints { get; }

        /// <inheritdoc/>
        public void Map(IRouteBuilder routes)
        {
            if (this.Constraints == null)
            {
                routes.MapRoute(
                    name: this.Name,
                    defaults: this.Defaults,
                    template: this.Template);
            }
            else
            {
                routes.MapRoute(
                    name: this.Name,
                    defaults: this.Defaults,
                    template: this.Template,
                    constraints: this.Constraints);
            }
        }

#if NETCOREAPP3_1 || NET6_0
        /// <inheritdoc/>
        public void Map(IEndpointRouteBuilder endpoints)
        {
            if (endpoints is null)
            {
                throw new ArgumentNullException(nameof(endpoints), "Parameter endpoints is null.");
            }

            if (this.Constraints == null)
            {
                endpoints.MapControllerRoute(
                    name: this.Name,
                    defaults: this.Defaults,
                    pattern: this.Template);
            }
            else
            {
                endpoints.MapControllerRoute(
                    name: this.Name,
                    defaults: this.Defaults,
                    pattern: this.Template,
                    constraints: this.Constraints);
            }
        }
#endif
    }
}
