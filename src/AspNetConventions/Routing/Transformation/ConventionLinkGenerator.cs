using System;
using System.Collections.Generic;
using AspNetConventions.Configuration.Options;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace AspNetConventions.Routing.Transformation
{
    /// <summary>
    /// A <see cref="LinkGenerator"/> decorator that maps route values passed with their original
    /// names (for example <c>UserId</c>) to the transformed route parameter names (for example <c>user-id</c>).
    /// </summary>
    /// <param name="inner">The link generator to decorate.</param>
    /// <param name="dataSource">The endpoint data source used to discover route parameter names.</param>
    /// <param name="options">The convention options.</param>
    /// <remarks>
    /// <para>
    /// Every URL helper (<c>Url.Action</c>, <c>Url.Page</c>, <c>asp-route-*</c> tag helpers, <c>RedirectToPage</c>, ...)
    /// generates links through <see cref="LinkGenerator"/>, so this is the single place where the mapping is needed.
    /// </para>
    /// <para>
    /// A value is renamed only when its name is not a route parameter of any endpoint, while its converted
    /// name is. Values that already use a route parameter name, and values meant for the query string, are left as-is.
    /// </para>
    /// </remarks>
    internal sealed class ConventionLinkGenerator(
        LinkGenerator inner,
        EndpointDataSource dataSource,
        IOptions<AspNetConventionOptions> options) : LinkGenerator, IDisposable
    {
        // Route values that select the endpoint rather than fill a route parameter
        private static readonly HashSet<string> _reservedKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "area", "controller", "action", "page", "handler",
        };

        private readonly LinkGenerator _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        private readonly EndpointDataSource _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));
        private readonly IOptions<AspNetConventionOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

        private RouteParameterNames? _routeParameterNames;

        public override string? GetPathByAddress<TAddress>(
            HttpContext httpContext,
            TAddress address,
            RouteValueDictionary values,
            RouteValueDictionary? ambientValues = null,
            PathString? pathBase = null,
            FragmentString fragment = default,
            LinkOptions? options = null)
        {
            return _inner.GetPathByAddress(httpContext, address, MapValues(address, values), ambientValues, pathBase, fragment, options);
        }

        public override string? GetPathByAddress<TAddress>(
            TAddress address,
            RouteValueDictionary values,
            PathString pathBase = default,
            FragmentString fragment = default,
            LinkOptions? options = null)
        {
            return _inner.GetPathByAddress(address, MapValues(address, values), pathBase, fragment, options);
        }

        public override string? GetUriByAddress<TAddress>(
            HttpContext httpContext,
            TAddress address,
            RouteValueDictionary values,
            RouteValueDictionary? ambientValues = null,
            string? scheme = null,
            HostString? host = null,
            PathString? pathBase = null,
            FragmentString fragment = default,
            LinkOptions? options = null)
        {
            return _inner.GetUriByAddress(httpContext, address, MapValues(address, values), ambientValues, scheme, host, pathBase, fragment, options);
        }

        public override string? GetUriByAddress<TAddress>(
            TAddress address,
            RouteValueDictionary values,
            string scheme,
            HostString host,
            PathString pathBase = default,
            FragmentString fragment = default,
            LinkOptions? options = null)
        {
            return _inner.GetUriByAddress(address, MapValues(address, values), scheme, host, pathBase, fragment, options);
        }

        public void Dispose()
        {
            (_inner as IDisposable)?.Dispose();
        }

        /// <summary>
        /// Returns the route values with original parameter names replaced by transformed names.
        /// </summary>
        private RouteValueDictionary MapValues<TAddress>(TAddress address, RouteValueDictionary values)
        {
            if (values == null || values.Count == 0 || !IsEnabled())
            {
                return values!;
            }

            var parameterNames = GetRouteParameterNames();
            var caseConverter = _options.Value.Route.GetCaseConverter();
            RouteValueDictionary? mapped = null;

            foreach (var (key, value) in values)
            {
                if (_reservedKeys.Contains(key) || parameterNames.Contains(key))
                {
                    continue;
                }

                var transformedKey = caseConverter.Convert(key);
                if (string.IsNullOrEmpty(transformedKey)
                    || string.Equals(transformedKey, key, StringComparison.OrdinalIgnoreCase)
                    || !parameterNames.Contains(transformedKey)
                    || values.ContainsKey(transformedKey))
                {
                    continue;
                }

                mapped ??= new RouteValueDictionary(values);
                mapped.Remove(key);
                mapped[transformedKey] = value;
            }

            if (mapped == null)
            {
                return values;
            }

            // Endpoint selection reads the explicit values from the address itself
            if (address is RouteValuesAddress routeValuesAddress
                && ReferenceEquals(routeValuesAddress.ExplicitValues, values))
            {
                routeValuesAddress.ExplicitValues = mapped;
            }

            return mapped;
        }

        private bool IsEnabled()
        {
            var route = _options.Value.Route;
            return route.IsEnabled
                && ((route.Controllers.IsEnabled && route.Controllers.TransformParameterNames)
                    || (route.RazorPages.IsEnabled && route.RazorPages.TransformParameterNames));
        }

        /// <summary>
        /// Gets the route parameter names of all endpoints, rebuilding them when the endpoints change.
        /// </summary>
        private HashSet<string> GetRouteParameterNames()
        {
            var current = _routeParameterNames;
            if (current != null && !current.ChangeToken.HasChanged)
            {
                return current.Names;
            }

            var changeToken = _dataSource.GetChangeToken();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var endpoint in _dataSource.Endpoints)
            {
                if (endpoint is RouteEndpoint routeEndpoint)
                {
                    foreach (var parameter in routeEndpoint.RoutePattern.Parameters)
                    {
                        names.Add(parameter.Name);
                    }
                }
            }

            _routeParameterNames = new RouteParameterNames(names, changeToken);
            return names;
        }

        private sealed record RouteParameterNames(HashSet<string> Names, IChangeToken ChangeToken);
    }
}
