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
        /// from <paramref name="options"/>, so their errors use the group's own configuration (envelope, mappers, hooks)
        /// even when MVC registered a different configuration. Error bodies are serialized with the application-wide
        /// Minimal API JSON options, like the endpoints' successful responses. Exceptions from other endpoints use the writer registered in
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

            // Writer for this group's endpoints, built from the group's own options. Error bodies use the
            // application-wide Minimal API JSON options, the same ones that write the endpoints' successful responses.
            var groupWriter = new ExceptionResponseWriter(Options.Create(options), logger)
            {
                SerializerOptions = app.Services
                    .GetService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()?.Value.SerializerOptions,
            };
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
        /// The <see cref="IApplicationBuilder.Properties"/> key that records which group configured the
        /// application-wide Minimal API JSON options.
        /// </summary>
        private const string MinimalApiJsonOwnerKey = "AspNetConventions.MinimalApiJsonOwner";

        /// <summary>
        /// Applies the group's JSON options to the application-wide Minimal API JSON options.
        /// </summary>
        /// <param name="app">The web application to configure JSON options for.</param>
        /// <param name="options">The JSON serialization options to apply.</param>
        /// <param name="prefix">The group prefix, used in the error message when groups conflict.</param>
        /// <returns>The same <see cref="WebApplication"/> instance for method chaining.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when another group already applied different JSON options.
        /// </exception>
        /// <remarks>
        /// ASP.NET Core reads request bodies and writes responses for every Minimal API endpoint with a single
        /// <see cref="Microsoft.AspNetCore.Http.Json.JsonOptions"/> instance, so the JSON options cannot differ
        /// between groups. The first group with JSON enabled configures them; later groups must use the same
        /// settings or disable JSON (<c>options.Json.IsEnabled = false</c>). MVC uses its own JSON options and is
        /// not affected.
        /// </remarks>
        internal static WebApplication UseHttpJsonOptions(
            this WebApplication app,
            JsonSerializationOptions options,
            string? prefix = null)
        {
            // Try to get the configured json options service
            var httpJsonOptions = app.Services.GetService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()?.Value;
            if (!options.IsEnabled || httpJsonOptions == null)
            {
                return app;
            }

            var properties = ((IApplicationBuilder)app).Properties;
            if (properties.TryGetValue(MinimalApiJsonOwnerKey, out var value) && value is MinimalApiJsonOwner owner)
            {
                if (!options.HasSameSettingsAs(owner.Options))
                {
                    throw new InvalidOperationException(
                        $"The Minimal API group '{FormatPrefix(prefix)}' configures different JSON options than the " +
                        $"group '{FormatPrefix(owner.Prefix)}'. ASP.NET Core uses one set of JSON options for every " +
                        "Minimal API endpoint (request bodies and responses), so JSON cannot differ between groups. " +
                        "Configure JSON in one UseAspNetConventions call and set options.Json.IsEnabled = false in the " +
                        "others, or use the same JSON settings in every group. MVC JSON options are separate and may differ.");
                }

                // Already applied by the first group
                return app;
            }

            properties[MinimalApiJsonOwnerKey] = new MinimalApiJsonOwner(prefix ?? string.Empty, options);

            // Apply json serializer options to existing service
            if (options.GetSerializerOptions() is JsonSerializerOptions serializerOptions)
            {
                httpJsonOptions.SerializerOptions.ApplyFrom(serializerOptions);
            }

            return app;
        }

        private static string FormatPrefix(string? prefix)
        {
            return string.IsNullOrEmpty(prefix) ? "/" : prefix;
        }

        /// <summary>
        /// The group whose JSON options were applied to the application-wide Minimal API JSON options.
        /// </summary>
        private sealed record MinimalApiJsonOwner(string Prefix, JsonSerializationOptions Options);
    }
}
