using System;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Extensions;
using AspNetConventions.Responses.Filters;
using AspNetConventions.Routing.Providers;
using AspNetConventions.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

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
        /// The name of the options instance that holds the Minimal API defaults, kept separate from the MVC options.
        /// </summary>
        internal const string MinimalApiOptionsName = "AspNetConventions.MinimalApi";

        /// <summary>
        /// Adds AspNetConventions for Minimal APIs: the application-wide Minimal API JSON options, the defaults for
        /// every <see cref="WithAspNetConventions(RouteGroupBuilder, Action{IMinimalApiGroupOptions}?)"/> group, and
        /// the services those groups rely on.
        /// </summary>
        /// <param name="services">The <see cref="IServiceCollection"/> to add the services to.</param>
        /// <param name="configure">An optional action to configure the Minimal API defaults. If null, default settings are used.</param>
        /// <returns>The same <see cref="IServiceCollection"/> instance so that additional calls can be chained.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="services"/> is null.</exception>
        /// <remarks>
        /// <para>
        /// Call this before <c>builder.Build()</c>. The options configured here play two roles:
        /// </para>
        /// <list type="bullet">
        /// <item><description>
        /// <see cref="AspNetConventionOptions.Json"/> configures the JSON options ASP.NET Core uses for <b>every</b>
        /// Minimal API endpoint (request bodies and responses). JSON cannot differ between groups.
        /// </description></item>
        /// <item><description>
        /// Everything else (routes, responses, exception handling) is the starting point of each group, which can
        /// override it in <see cref="WithAspNetConventions(RouteGroupBuilder, Action{IMinimalApiGroupOptions}?)"/>.
        /// </description></item>
        /// </list>
        /// <para>
        /// MVC is configured separately with <see cref="AddAspNetConventions(IMvcBuilder, Action{AspNetConventionOptions}?)"/>
        /// and keeps its own JSON options. Calling this method more than once is safe; every <paramref name="configure"/>
        /// action is applied.
        /// </para>
        /// </remarks>
        public static IServiceCollection AddMinimalApiConventions(
            this IServiceCollection services,
            Action<AspNetConventionOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(services);

            services.AddSharedConventionServices();
            services.TryAddSingleton<MinimalApiConventionsMarker>();

            // Minimal API defaults, separate from the (unnamed) MVC options
            var optionsBuilder = services.AddOptions<AspNetConventionOptions>(MinimalApiOptionsName);
            if (configure != null)
            {
                optionsBuilder.Configure(configure);
            }

            // Application-wide Minimal API JSON options
            services.TryAddEnumerable(
                ServiceDescriptor.Singleton<
                    IConfigureOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>,
                    MinimalApiJsonOptionsSetup>());

            // Convert the keys of validation errors that are not wrapped
            services.AddHttpContextAccessor();
            services.TryAddEnumerable(
                ServiceDescriptor.Singleton<
                    IPostConfigureOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>,
                    MinimalApiValidationErrorsSetup>());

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
            builder.Services.AddSharedConventionServices();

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
        /// Applies AspNetConventions to the Minimal API endpoints of a route group.
        /// </summary>
        /// <param name="group">The route group, for example <c>app.MapGroup("api")</c>.</param>
        /// <param name="configure">
        /// An optional action to override the Minimal API defaults for this group. It receives a copy of the options
        /// configured in <see cref="AddMinimalApiConventions(IServiceCollection, Action{AspNetConventionOptions}?)"/>,
        /// without the JSON options, which are application-wide.
        /// </param>
        /// <returns>The same <see cref="RouteGroupBuilder"/> so that endpoints can be mapped on it.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="group"/> is null.</exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when <see cref="AddMinimalApiConventions(IServiceCollection, Action{AspNetConventionOptions}?)"/>
        /// was not called, or when <paramref name="configure"/> changes the JSON options (by casting to
        /// <see cref="AspNetConventionOptions"/>).
        /// </exception>
        /// <remarks>
        /// <para>
        /// Routes, response formatting and exception handling apply to the endpoints of this group (including nested
        /// groups) and can differ between groups. JSON options are application-wide for Minimal APIs, so they are
        /// configured in <see cref="AddMinimalApiConventions(IServiceCollection, Action{AspNetConventionOptions}?)"/>
        /// and are not part of <see cref="IMinimalApiGroupOptions"/>.
        /// </para>
        /// <para>
        /// Exceptions thrown while an endpoint of the group runs (parameter binding, filters, the handler and its
        /// result) are written as error responses built from this group's options. Exceptions from middleware and from
        /// endpoints outside the group are not handled.
        /// </para>
        /// </remarks>
        public static RouteGroupBuilder WithAspNetConventions(
            this RouteGroupBuilder group,
            Action<IMinimalApiGroupOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(group);

            var services = ((IEndpointRouteBuilder)group).ServiceProvider;
            if (services.GetService<MinimalApiConventionsMarker>() == null)
            {
                throw new InvalidOperationException(
                    "WithAspNetConventions() requires the AspNetConventions Minimal API services. Call " +
                    "builder.Services.AddMinimalApiConventions() before builder.Build().");
            }

            // Start from a copy of the Minimal API defaults. The group sees it through IMinimalApiGroupOptions,
            // which has no JSON options; the check below only catches a cast to AspNetConventionOptions.
            var defaults = services
                .GetRequiredService<IOptionsMonitor<AspNetConventionOptions>>()
                .Get(MinimalApiOptionsName);

            var options = (AspNetConventionOptions)defaults.Clone();
            configure?.Invoke(options);

            if (!options.Json.HasSameSettingsAs(defaults.Json))
            {
                throw new InvalidOperationException(
                    "Minimal API JSON options are application-wide: ASP.NET Core uses one set of JSON options for every " +
                    "Minimal API endpoint, so they cannot be changed per group. Configure options.Json in " +
                    "builder.Services.AddMinimalApiConventions(options => ...) instead of WithAspNetConventions().");
            }

            group.AddEndpointFilter(new ResponseConventionEndpointFilter(options));

            // Apply endpoint conventions
            group.UseEndpointConventions(options);

            // Write the group's exceptions as error responses. Registered after the route conventions so it
            // wraps everything they add to the request pipeline.
            group.UseExceptionHandling(options, services);

            return group;
        }

        /// <summary>
        /// Adds the services shared by MVC and Minimal APIs. Calling it more than once is safe.
        /// </summary>
        private static IServiceCollection AddSharedConventionServices(this IServiceCollection services)
        {
            // Describe renamed Minimal API route parameters under their new names (OpenAPI)
            services.TryAddEnumerable(
                ServiceDescriptor.Transient<IApiDescriptionProvider, ConventionApiDescriptionProvider>());

            // Match original route value names to renamed Minimal API parameters in generated URLs
            services.AddConventionLinkGenerator(includeMvcParameterNames: false);

            return services;
        }

        /// <summary>
        /// Marks that <see cref="AddMinimalApiConventions(IServiceCollection, Action{AspNetConventionOptions}?)"/> has been called.
        /// </summary>
        private sealed class MinimalApiConventionsMarker
        {
        }
    }
}
