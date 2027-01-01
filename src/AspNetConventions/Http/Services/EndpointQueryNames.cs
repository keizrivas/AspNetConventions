using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using AspNetConventions.Configuration.Options.Route;
using AspNetConventions.Extensions;
using AspNetConventions.Routing.ModelBinding;
using AspNetConventions.Routing.Models;
using AspNetConventions.Routing.Transformation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AspNetConventions.Http.Services
{
    /// <summary>
    /// Finds the query string keys that the parameters of the current endpoint are bound from.
    /// </summary>
    /// <remarks>
    /// MVC parameters are renamed by the route conventions (<c>pageSize</c> binds from <c>page-size</c>), while
    /// Minimal API query parameters keep the name declared by the handler, unless
    /// <see cref="MinimalApiRouteOptions.TransformQueryParameters"/> is enabled (the default).
    /// </remarks>
    internal static class EndpointQueryNames
    {
        private static readonly ConditionalWeakTable<Endpoint, string[]> _cache = [];

        /// <summary>
        /// Gets the key the endpoint binds for the given parameter name, ignoring case, hyphens and underscores.
        /// </summary>
        /// <param name="httpContext">The HTTP context of the current request.</param>
        /// <param name="parameterName">The configured parameter name.</param>
        /// <returns>The bound key, or null if the endpoint does not declare the parameter.</returns>
        public static string? Find(HttpContext httpContext, string parameterName)
        {
            var endpoint = httpContext.GetEndpoint();
            if (endpoint == null)
            {
                return null;
            }

            if (!_cache.TryGetValue(endpoint, out var names))
            {
                names = [.. GetNames(endpoint, httpContext.RequestServices)];
                _cache.AddOrUpdate(endpoint, names);
            }

            var normalized = parameterName.NormalizeQueryKey();
            var name = Array.Find(names, candidate => candidate.NormalizeQueryKey() == normalized);

            // Query string keys are case-insensitive, so keep the configured casing
            return string.Equals(name, parameterName, StringComparison.OrdinalIgnoreCase) ? parameterName : name;
        }

        private static IEnumerable<string> GetNames(Endpoint endpoint, IServiceProvider services)
        {
            if (endpoint.Metadata.GetMetadata<ActionDescriptor>() is { } action)
            {
                return GetActionNames(action, services.GetService<IModelMetadataProvider>());
            }

            return endpoint.Metadata.GetMetadata<MethodInfo>() is { } handler
                ? GetHandlerNames(handler, endpoint)
                : [];
        }

        private static IEnumerable<string> GetActionNames(ActionDescriptor action, IModelMetadataProvider? metadataProvider)
        {
            foreach (var parameter in action.Parameters.Concat(action.BoundProperties))
            {
                if (!AcceptsQuery(parameter.BindingInfo?.BindingSource))
                {
                    continue;
                }

                if (!ModelTypeClassifier.IsComplexType(parameter.ParameterType))
                {
                    yield return parameter.BindingInfo?.BinderModelName ?? parameter.Name;
                    continue;
                }

                if (metadataProvider == null)
                {
                    continue;
                }

                // Properties of a model such as [FromQuery] PageRequest request
                foreach (var property in metadataProvider.GetMetadataForType(parameter.ParameterType).Properties)
                {
                    if (AcceptsQuery(property.BindingSource) && (property.BinderModelName ?? property.PropertyName) is { } name)
                    {
                        yield return name;
                    }
                }
            }
        }

        private static bool AcceptsQuery(BindingSource? source)
        {
            return source?.CanAcceptDataFrom(BindingSource.Query) != false;
        }

        private static IEnumerable<string> GetHandlerNames(MethodInfo handler, Endpoint endpoint)
        {
            var renamed = endpoint.Metadata.GetMetadata<RenamedQueryParametersMetadata>()?.Parameters;

            return HandlerQueryParameters.Get(handler, (endpoint as RouteEndpoint)?.RoutePattern)
                .Select(parameter => renamed?.GetValueOrDefault(parameter.Name) ?? parameter.Name);
        }
    }
}
