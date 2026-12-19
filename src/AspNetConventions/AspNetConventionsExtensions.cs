using System;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Extensions;
using AspNetConventions.Responses.Filters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AspNetConventions
{
    /// <summary>
    /// Provides extension methods for configuring standardized ASP.NET Core conventions and services for MVC and
    /// Minimal API applications.
    /// </summary>
    /// <remarks>
    /// AspNetConventions standardizes route naming, response formatting, JSON serialization, and exception handling
    /// across your application, providing consistent APIs for Razor pages, MVC controllers and Minimal API endpoints.
    /// </remarks>
    public static class AspNetConventionsExtensions
    {
        /// <summary>
        /// Adds AspNetConventions to the MVC services with optional configuration.
        /// </summary>
        /// <param name="builder">The <see cref="IMvcBuilder"/> to configure.</param>
        /// <param name="configure">An optional action to configure conventions. If null, default settings are used.</param>
        /// <returns>The same <see cref="IMvcBuilder"/> instance so that additional calls can be chained.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> is null.</exception>
        public static IMvcBuilder AddAspNetConventions(
            this IMvcBuilder builder,
            Action<AspNetConventionOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(builder);

            // Add options to the service collection
            builder.Services
                .AddOptions<AspNetConventionOptions>()
                .ValidateOnStart();

            // Apply user configuration if provided
            if (configure != null)
            {
                builder.Services.Configure(configure);
            }

            // Add JSON serialization settings
            builder.AddMvcJsonOptions();

            // Add exception response writer
            builder.AddExceptionResponseWriter();

            // Add MVC and Razor Page conventions
            builder.AddRazorPageConventions();
            builder.AddMvcConventions();

            // Match original route value names to transformed parameter names in generated URLs
            builder.AddConventionLinkGenerator();

            return builder;
        }

        /// <summary>
        /// Configures the application to use AspNetConventions for Minimal APIs, without a route prefix.
        /// </summary>
        /// <param name="app">The <see cref="WebApplication"/> to configure.</param>
        /// <param name="configure">An action to configure conventions.</param>
        /// <returns>A root-level <see cref="RouteGroupBuilder"/>, enabling endpoint chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="app"/> is null.</exception>
        public static RouteGroupBuilder UseAspNetConventions(
            this WebApplication app,
            Action<AspNetConventionOptions> configure)
        {
            return app.UseAspNetConventions(string.Empty, configure);
        }

        /// <summary>
        /// Configures the application to use AspNetConventions for Minimal APIs.
        /// </summary>
        /// <param name="app">The <see cref="WebApplication"/> to configure.</param>
        /// <param name="prefix">
        /// An optional route prefix applied to all endpoints registered on the returned group.
        /// Defaults to <c>""</c>, which creates a root-level group with no path prefix.
        /// </param>
        /// <param name="configure">An optional action to configure conventions. If null, default settings are used.</param>
        /// <returns>A <see cref="RouteGroupBuilder"/> for the configured API group, enabling endpoint chaining.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="app"/> is null.</exception>
        public static RouteGroupBuilder UseAspNetConventions(
            this WebApplication app,
            string prefix = "",
            Action<AspNetConventionOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(app);
            prefix ??= string.Empty;

            // Build and validate options
            var options = new AspNetConventionOptions();
            configure?.Invoke(options);

            var group = app.MapGroup(prefix);
            group.AddEndpointFilter(new ResponseConventionEndpointFilter(options));

            // Apply endpoint conventions
            group.UseEndpointConventions(options, prefix);

            // Apply JSON serialization settings
            app.UseHttpJsonOptions(options.Json);

            // Apply exception handling middleware
            app.UseExceptionHandlingMiddleware(group, options);

            return group;
        }
    }
}
