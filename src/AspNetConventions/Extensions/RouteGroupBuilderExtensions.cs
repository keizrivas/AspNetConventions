using System;
using System.Collections.Generic;
using System.Text.Json;
using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling.Abstractions;
using AspNetConventions.ExceptionHandling.Handlers;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Routing.Transformation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Extensions
{
    /// <summary>
    /// Extension methods for IEndpointRouteBuilder.
    /// </summary>
    internal static partial class RouteGroupBuilderExtensions
    {
        /// <summary>
        /// Applies route conventions to endpoints in the route group.
        /// </summary>
        /// <param name="group">The route group builder to apply conventions to.</param>
        /// <param name="options">The AspNetConventions configuration options.</param>
        /// <param name="prefix">The group prefix, used to match exclusion patterns relative to the group.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="group"/> or <paramref name="options"/> is null.</exception>
        /// <remarks>
        /// This method applies route transformations to all endpoints in the group when route conventions are enabled
        /// for Minimal APIs. It uses an <see cref="EndpointTransformer"/> to modify route patterns according
        /// to the configured naming conventions.
        /// </remarks>
        internal static void UseEndpointConventions(
            this RouteGroupBuilder group,
            AspNetConventionOptions options,
            string? prefix = null)
        {
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(options);

            if (!options.Route.IsEnabled || !options.Route.MinimalApi.IsEnabled)
            {
                return;
            }

            var transformer = new EndpointTransformer(options, prefix);
            ((IEndpointConventionBuilder)group).Finally(builder =>
            {
                if (builder is not RouteEndpointBuilder routeEndpointBuilder)
                {
                    return;
                }

                // Controllers and Razor Pages mapped inside the group (e.g. group.MapControllers()) follow
                // the MVC conventions, not the Minimal API ones.
                if (IsMvcEndpoint(routeEndpointBuilder.Metadata))
                {
                    return;
                }

                transformer.TransformRoutePattern(routeEndpointBuilder);
            });
        }

        /// <summary>
        /// Determines whether the endpoint belongs to a controller action or Razor Page.
        /// </summary>
        private static bool IsMvcEndpoint(IList<object> metadata)
        {
            for (var i = 0; i < metadata.Count; i++)
            {
                if (metadata[i] is ActionDescriptor)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Configures exception handling middleware for the web application.
        /// </summary>
        /// <param name="app">The web application to configure exception handling for.</param>
        /// <param name="group">The route group whose endpoints use <paramref name="options"/>.</param>
        /// <param name="options">The AspNetConventions configuration options.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="app"/>, <paramref name="group"/> or <paramref name="options"/> is null.</exception>
        /// <remarks>
        /// This method configures the ASP.NET Core exception handling middleware to use AspNetConventions'
        /// standardized exception handling. Endpoints of <paramref name="group"/> are tagged with a writer built
        /// from <paramref name="options"/>, so their errors use the group's own configuration even when MVC (or another
        /// group) registered a different configuration. Exceptions from other endpoints use the writer registered in
        /// the service container, falling back to the group's writer.
        /// </remarks>
        internal static void UseExceptionHandlingMiddleware(
            this WebApplication app,
            RouteGroupBuilder group,
            AspNetConventionOptions options)
        {
            ArgumentNullException.ThrowIfNull(app);
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(options);

            // Get services
            var logger = app.Services.GetService<ILogger<GlobalExceptionHandler>>()
                ?? NullLogger<GlobalExceptionHandler>.Instance;

            // Writer for this group's endpoints, built from the group's own options
            var groupWriter = new ExceptionResponseWriter(Options.Create(options), logger);
            group.WithMetadata(new ExceptionHandlingEndpointMetadata(groupWriter));

            // Writer for any other endpoint (for example, MVC actions)
            var fallbackWriter = app.Services.GetService<IExceptionResponseWriter>() ?? groupWriter;

            app.UseExceptionHandler(exceptionHandlerApp =>
            {
                exceptionHandlerApp.Run(async context =>
                {
                    // Get the exception from the feature
                    var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();

                    if (exceptionFeature == null)
                    {
                        // No exception found, set default status code
                        context.Response.StatusCode = (int)options.Response.ErrorResponse.DefaultStatusCode;
                        return;
                    }

                    var writer = exceptionFeature.Endpoint?.Metadata
                        .GetMetadata<ExceptionHandlingEndpointMetadata>()?.Writer
                        ?? fallbackWriter;

                    // Re-throws the original exception when it should not be handled
                    await writer.WriteResponseAsync(
                        context,
                        exceptionFeature.Error,
                        context.RequestAborted).ConfigureAwait(false);
                });
            });
        }

        /// <summary>
        /// Applies HTTP JSON options to the web application's existing JSON configuration.
        /// </summary>
        /// <param name="app">The web application to configure JSON options for.</param>
        /// <param name="options">The JSON serialization options to apply.</param>
        /// <returns>The same <see cref="WebApplication"/> instance for method chaining.</returns>
        /// <remarks>
        /// This method applies AspNetConventions JSON serialization options to the existing HTTP JSON options
        /// service. If the JSON options service is not available or options are disabled, the application is
        /// returned unchanged.
        /// </remarks>
        internal static WebApplication UseHttpJsonOptions(this WebApplication app, JsonSerializationOptions options)
        {
            // Try to get the configured json options service
            var httpJsonOptions = app.Services.GetService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()?.Value;
            if (!options.IsEnabled || httpJsonOptions == null)
            {
                return app;
            }

            // Apply json serializer options to existing service
            if (options.GetSerializerOptions() is JsonSerializerOptions serializerOptions)
            {
                httpJsonOptions.SerializerOptions.ApplyFrom(serializerOptions);
            }

            return app;
        }
    }
}
