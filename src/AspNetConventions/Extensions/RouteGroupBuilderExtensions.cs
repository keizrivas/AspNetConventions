using System;
using System.Collections.Generic;
using System.Linq;
using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling.Handlers;
using AspNetConventions.Responses.Filters;
using AspNetConventions.Routing.Transformation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Extensions
{
    /// <summary>
    /// Extension methods that apply AspNetConventions to the endpoints of a <see cref="RouteGroupBuilder"/>.
    /// </summary>
    internal static class RouteGroupBuilderExtensions
    {
        /// <summary>
        /// Applies route conventions to endpoints in the route group.
        /// </summary>
        /// <param name="group">The route group builder to apply conventions to.</param>
        /// <param name="options">The AspNetConventions configuration options.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="group"/> or <paramref name="options"/> is null.</exception>
        /// <remarks>
        /// This method applies route transformations to all endpoints in the group when route conventions are enabled
        /// for Minimal APIs. It uses an <see cref="EndpointTransformer"/> to modify route patterns according
        /// to the configured naming conventions.
        /// </remarks>
        internal static void UseEndpointConventions(
            this RouteGroupBuilder group,
            AspNetConventionOptions options)
        {
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(options);

            var transformer = options.Route.IsEnabled && options.Route.MinimalApi.IsEnabled
                ? new EndpointTransformer(options)
                : null;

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

                if (transformer == null)
                {
                    EndpointTransformer.KeepParameterNames(routeEndpointBuilder);
                    return;
                }

                // A nested group is processed first, and decides the parameter names
                var keepParameterNames = EndpointTransformer.HasParameterNames(routeEndpointBuilder);

                // Before the route, so the query parameters are told apart from the original route parameters
                transformer.TransformQueryParameters(routeEndpointBuilder);
                transformer.TransformRoutePattern(routeEndpointBuilder, keepParameterNames);
            });
        }

        /// <summary>
        /// Formats the responses of the endpoints in the route group.
        /// </summary>
        /// <param name="group">The route group whose endpoints use <paramref name="options"/>.</param>
        /// <param name="options">The AspNetConventions configuration options of the group.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="group"/> or <paramref name="options"/> is null.</exception>
        /// <remarks>
        /// Only the innermost convention group of an endpoint formats its responses. Otherwise an enclosing group
        /// would wrap the responses that a nested group leaves as they are.
        /// </remarks>
        internal static void UseResponseConventions(
            this RouteGroupBuilder group,
            AspNetConventionOptions options)
        {
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(options);

            var filter = new ResponseConventionEndpointFilter(options);

            ((IEndpointConventionBuilder)group).Add(builder =>
            {
                // The conventions of the enclosing groups run first, so the last group is the innermost one
                builder.Metadata.Add(new ResponseConventionGroup(filter));

                // Filters are built after every convention ran
                builder.FilterFactories.Add((_, next) =>
                    builder.Metadata.OfType<ResponseConventionGroup>().Last().Filter == filter
                        ? context => filter.InvokeAsync(context, next)
                        : next);
            });
        }

        /// <summary>
        /// Writes the exceptions thrown by the group's endpoints as error responses built from the group's options.
        /// </summary>
        /// <param name="group">The route group whose endpoints use <paramref name="options"/>.</param>
        /// <param name="options">The AspNetConventions configuration options of the group.</param>
        /// <param name="services">The application services.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="group"/>, <paramref name="options"/> or <paramref name="services"/> is null.
        /// </exception>
        /// <remarks>
        /// Each endpoint's request delegate is wrapped, so exceptions from parameter binding, endpoint filters, the
        /// handler and its result are handled without middleware, and each group uses its own options. Error bodies
        /// are serialized with the application-wide Minimal API JSON options, like the endpoints' successful responses.
        /// Exceptions the options exclude are re-thrown, so the rest of the pipeline (for example the developer
        /// exception page) still sees them.
        /// </remarks>
        internal static void UseExceptionHandling(
            this RouteGroupBuilder group,
            AspNetConventionOptions options,
            IServiceProvider services)
        {
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(services);

            if (!options.ExceptionHandling.IsEnabled)
            {
                return;
            }

            var logger = services.GetService<ILogger<GlobalExceptionHandler>>()
                ?? NullLogger<GlobalExceptionHandler>.Instance;

            var writer = new ExceptionResponseWriter(Options.Create(options), logger)
            {
                SerializerOptions = services
                    .GetService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>()?.Value.SerializerOptions,
            };

            ((IEndpointConventionBuilder)group).Finally(builder =>
            {
                if (builder.RequestDelegate is not { } inner || IsMvcEndpoint(builder.Metadata))
                {
                    return;
                }

                builder.RequestDelegate = async context =>
                {
                    try
                    {
                        await inner(context).ConfigureAwait(false);
                    }
                    catch (Exception exception) when (!context.Response.HasStarted)
                    {
                        var handled = await writer
                            .TryWriteResponseAsync(context, exception, context.RequestAborted)
                            .ConfigureAwait(false);

                        // Excluded exceptions continue to the rest of the pipeline
                        if (!handled)
                        {
                            throw;
                        }
                    }
                };
            });
        }

        /// <summary>
        /// Endpoint metadata that records the response filter of a convention group.
        /// </summary>
        private sealed record ResponseConventionGroup(ResponseConventionEndpointFilter Filter);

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
    }
}
