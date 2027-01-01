using System;
using System.Collections.Generic;
using System.Linq;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Routing.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace AspNetConventions.Routing.Transformation
{
    /// <summary>
    /// A <see cref="LinkGenerator"/> decorator that maps route values passed with their original
    /// names (for example <c>UserId</c>) to the transformed route parameter names (for example <c>user-id</c>).
    /// </summary>
    /// <param name="inner">The link generator to decorate.</param>
    /// <param name="services">The application service provider, used to resolve endpoint address schemes.</param>
    /// <param name="dataSource">The endpoint data source used to discover route parameter names.</param>
    /// <param name="mvcOptions">
    /// The application-wide convention options used for MVC and Razor Pages parameter names, or <see langword="null"/>
    /// when only Minimal API endpoints are configured.
    /// </param>
    /// <remarks>
    /// <para>
    /// Every URL helper (<c>Url.Action</c>, <c>Url.Page</c>, <c>asp-route-*</c> tag helpers, <c>RedirectToPage</c>,
    /// <c>LinkGenerator.GetPathByName</c>, <c>Results.CreatedAtRoute</c>, ...) generates links through
    /// <see cref="LinkGenerator"/>, so this is the single place where the mapping is needed.
    /// </para>
    /// <para>
    /// Minimal API endpoints record their renamed parameters as metadata, so values are mapped using the exact
    /// renames of the endpoints the address resolves to. When those endpoints disagree, nothing is renamed.
    /// </para>
    /// <para>
    /// For MVC and Razor Pages, a value is renamed only when its name is not a route parameter of any endpoint,
    /// while its converted name is. Values that already use a route parameter name, and values meant for the
    /// query string, are left as-is.
    /// </para>
    /// </remarks>
    internal sealed class ConventionLinkGenerator(
        LinkGenerator inner,
        IServiceProvider services,
        EndpointDataSource dataSource,
        IOptions<AspNetConventionOptions>? mvcOptions) : LinkGenerator, IDisposable
    {
        // Route values that select the endpoint rather than fill a route parameter
        private static readonly HashSet<string> _reservedKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "area", "controller", "action", "page", "handler",
        };

        private readonly LinkGenerator _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        private readonly IServiceProvider _services = services ?? throw new ArgumentNullException(nameof(services));
        private readonly EndpointDataSource _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

        private EndpointState? _endpointState;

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
            if (values == null || values.Count == 0)
            {
                return values!;
            }

            var state = GetEndpointState();
            var mapped = state.HasRenamedEndpoints ? MapMinimalApiValues(address, values) : null;

            if (IsMvcMappingEnabled())
            {
                mapped = MapMvcValues(mapped ?? values, state.ParameterNames) ?? mapped;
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

        /// <summary>
        /// Renames values using the renamed parameters recorded on the Minimal API endpoints the address resolves to.
        /// </summary>
        /// <returns>The mapped values, or <see langword="null"/> when nothing was renamed.</returns>
        private RouteValueDictionary? MapMinimalApiValues<TAddress>(TAddress address, RouteValueDictionary values)
        {
            var scheme = _services.GetService<IEndpointAddressScheme<TAddress>>();
            if (scheme == null)
            {
                return null;
            }

            Dictionary<string, string>? renames = null;
            HashSet<string>? unmappable = null;

            foreach (var endpoint in scheme.FindEndpoints(address))
            {
                if (endpoint is not RouteEndpoint routeEndpoint)
                {
                    continue;
                }

                // A candidate that really has the original name as a parameter must receive it unchanged
                foreach (var parameter in routeEndpoint.RoutePattern.Parameters)
                {
                    (unmappable ??= new(StringComparer.OrdinalIgnoreCase)).Add(parameter.Name);
                }

                foreach (var (originalName, newName) in GetRenamedParameters(routeEndpoint))
                {
                    renames ??= new(StringComparer.OrdinalIgnoreCase);
                    if (renames.TryGetValue(originalName, out var existing)
                        && !string.Equals(existing, newName, StringComparison.OrdinalIgnoreCase))
                    {
                        // Candidates disagree on the new name: leave the value alone
                        (unmappable ??= new(StringComparer.OrdinalIgnoreCase)).Add(originalName);
                    }

                    renames[originalName] = newName;
                }
            }

            if (renames == null)
            {
                return null;
            }

            RouteValueDictionary? mapped = null;
            foreach (var (key, value) in values)
            {
                if (unmappable?.Contains(key) == true
                    || !renames.TryGetValue(key, out var transformedKey)
                    || values.ContainsKey(transformedKey))
                {
                    continue;
                }

                mapped ??= new RouteValueDictionary(values);
                mapped.Remove(key);
                mapped[transformedKey] = value;
            }

            return mapped;
        }

        /// <summary>
        /// Gets the route and query string parameters renamed in a Minimal API endpoint, by their original name.
        /// </summary>
        private static IEnumerable<(string OriginalName, string NewName)> GetRenamedParameters(Endpoint endpoint)
        {
            var route = endpoint.Metadata.GetMetadata<RenamedRouteParametersMetadata>()?.Parameters
                .Select(item => (item.Key, item.Value.Name)) ?? [];

            var query = endpoint.Metadata.GetMetadata<RenamedQueryParametersMetadata>()?.Parameters
                .Select(item => (item.Key, item.Value)) ?? [];

            return route.Concat(query);
        }

        /// <summary>
        /// Renames values whose converted name is a route parameter of some endpoint (MVC and Razor Pages).
        /// </summary>
        /// <returns>The mapped values, or <see langword="null"/> when nothing was renamed.</returns>
        private RouteValueDictionary? MapMvcValues(RouteValueDictionary values, HashSet<string> parameterNames)
        {
            var caseConverter = mvcOptions!.Value.Route.GetCaseConverter();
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

            return mapped;
        }

        private bool IsMvcMappingEnabled()
        {
            if (mvcOptions == null)
            {
                return false;
            }

            var route = mvcOptions.Value.Route;
            return route.IsEnabled
                && ((route.Controllers.IsEnabled && route.Controllers.TransformParameterNames)
                    || (route.RazorPages.IsEnabled && route.RazorPages.TransformParameterNames));
        }

        /// <summary>
        /// Gets what is known about the current endpoints, rebuilding it when the endpoints change.
        /// </summary>
        private EndpointState GetEndpointState()
        {
            var current = _endpointState;
            if (current != null && !current.ChangeToken.HasChanged)
            {
                return current;
            }

            var changeToken = _dataSource.GetChangeToken();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var hasRenamedEndpoints = false;

            foreach (var endpoint in _dataSource.Endpoints)
            {
                if (endpoint is RouteEndpoint routeEndpoint)
                {
                    foreach (var parameter in routeEndpoint.RoutePattern.Parameters)
                    {
                        names.Add(parameter.Name);
                    }
                }

                hasRenamedEndpoints = hasRenamedEndpoints || GetRenamedParameters(endpoint).Any();
            }

            current = new EndpointState(names, hasRenamedEndpoints, changeToken);
            _endpointState = current;
            return current;
        }

        private sealed record EndpointState(HashSet<string> ParameterNames, bool HasRenamedEndpoints, IChangeToken ChangeToken);
    }
}
