using System;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Extensions;
using AspNetConventions.Responses.Filters;
using AspNetConventions.Routing.Providers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
        /// Adds the AspNetConventions services required by Minimal APIs.
        /// </summary>
        /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
        /// <returns>The same <see cref="IServiceCollection"/> instance so that additional calls can be chained.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is null.</exception>
        /// <remarks>
        /// <para>
        /// Call this before <c>builder.Build()</c> in applications that use Minimal APIs with
        /// <see cref="UseAspNetConventions(WebApplication, string, Action{AspNetConventionOptions}?)"/>.
        /// Minimal API conventions are configured per route group by <c>UseAspNetConventions</c>; this method only
        /// registers the services those groups rely on, so it takes no options.
        /// </para>
        /// <para>
        /// It makes API descriptions (and the OpenAPI documents built from them by Swashbuckle,
        /// Microsoft.AspNetCore.OpenApi or NSwag) report renamed Minimal API route parameters under their new names,
        /// and lets URL generation (<c>LinkGenerator</c>, <c>Results.CreatedAtRoute</c>, ...) accept route values
        /// under the original parameter names.
        /// </para>
        /// <para>
        /// <see cref="AddAspNetConventions(IMvcBuilder, Action{AspNetConventionOptions}?)"/> calls this method,
        /// and calling it more than once is safe.
        /// </para>
        /// </remarks>
        public static IServiceCollection AddAspNetConventions(this IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);

            services.TryAddSingleton<AspNetConventionsServicesMarker>();
            services.TryAddEnumerable(
                ServiceDescriptor.Transient<IApiDescriptionProvider, ConventionApiDescriptionProvider>());

            // Match original route value names to renamed Minimal API parameters in generated URLs
            services.AddConventionLinkGenerator(includeMvcParameterNames: false);

            return services;
        }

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

            // Add the services shared with Minimal APIs
            builder.Services.AddAspNetConventions();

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
            app.UseHttpJsonOptions(options.Json, prefix);

            // Apply exception handling middleware
            app.UseExceptionHandlingMiddleware(group, options);

            EnsureConventionServicesRegistered(app, options);

            return group;
        }

        /// <summary>
        /// Fails fast when renamed Minimal API route parameters would be described under their original names,
        /// because API descriptions are in use but <see cref="AddAspNetConventions(IServiceCollection)"/> was not called.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// Thrown when route parameters are renamed, API descriptions (OpenAPI) are registered and the
        /// AspNetConventions services are missing.
        /// </exception>
        /// <remarks>
        /// Without the services, OpenAPI documents describe a renamed parameter as a query string parameter and the
        /// path placeholder as undeclared, so Swagger UI and Scalar send broken requests. Applications without
        /// API descriptions are not affected.
        /// </remarks>
        private static void EnsureConventionServicesRegistered(WebApplication app, AspNetConventionOptions options)
        {
            var route = options.Route;
            if (!route.IsEnabled || !route.MinimalApi.IsEnabled || !route.MinimalApi.TransformRouteParameters)
            {
                return;
            }

            if (app.Services.GetService<IApiDescriptionGroupCollectionProvider>() == null
                || app.Services.GetService<AspNetConventionsServicesMarker>() != null)
            {
                return;
            }

            throw new InvalidOperationException(
                "Minimal API route parameters are renamed (Route.MinimalApi.TransformRouteParameters is enabled) and " +
                "API descriptions are in use (OpenAPI, Swagger, Scalar), but the AspNetConventions services are not " +
                "registered. Call builder.Services.AddAspNetConventions() before builder.Build(), or set " +
                "Route.MinimalApi.TransformRouteParameters to false.");
        }

        /// <summary>
        /// Marks that <see cref="AddAspNetConventions(IServiceCollection)"/> has been called.
        /// </summary>
        private sealed class AspNetConventionsServicesMarker
        {
        }
    }
}
