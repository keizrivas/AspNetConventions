using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AspNetConventions.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace AspNetConventions.Routing.Transformation
{
    /// <summary>
    /// Finds the parameters that a Minimal API handler binds from the query string.
    /// </summary>
    internal static class HandlerQueryParameters
    {
        /// <summary>
        /// Gets the query string parameters of a handler, including the properties of <c>[AsParameters]</c> types.
        /// </summary>
        /// <param name="handler">The handler method.</param>
        /// <param name="routePattern">The route of the endpoint, whose parameters are not bound from the query string.</param>
        public static IEnumerable<HandlerQueryParameter> Get(MethodInfo handler, RoutePattern? routePattern)
        {
            foreach (var parameter in handler.GetParameters())
            {
                if (!parameter.IsDefined(typeof(AsParametersAttribute), inherit: false))
                {
                    if (Create(parameter.Name, parameter.ParameterType, parameter.GetCustomAttributes(inherit: true), routePattern) is { } item)
                    {
                        yield return item;
                    }

                    continue;
                }

                // Attributes of a positional record are declared on its constructor parameters
                var constructorParameters = parameter.ParameterType.GetConstructors()
                    .SelectMany(constructor => constructor.GetParameters())
                    .ToArray();

                foreach (var property in parameter.ParameterType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    var attributes = constructorParameters
                        .Where(item => string.Equals(item.Name, property.Name, StringComparison.OrdinalIgnoreCase))
                        .SelectMany(item => item.GetCustomAttributes(inherit: true))
                        .Concat(property.GetCustomAttributes(inherit: true));

                    if (Create(property.Name, property.PropertyType, attributes, routePattern) is { } item)
                    {
                        yield return item;
                    }
                }
            }
        }

        private static HandlerQueryParameter? Create(
            string? name,
            Type type,
            IEnumerable<object> attributes,
            RoutePattern? routePattern)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            foreach (var attribute in attributes)
            {
                switch (attribute)
                {
                    case IFromQueryMetadata fromQuery:
                        return string.IsNullOrEmpty(fromQuery.Name)
                            ? new(name, HasExplicitName: false)
                            : new(fromQuery.Name, HasExplicitName: true);

                    case IFromRouteMetadata or IFromHeaderMetadata or IFromBodyMetadata or IFromFormMetadata
                        or IFromServiceMetadata or FromKeyedServicesAttribute:
                        return null;
                }
            }

            // Without an attribute, a name declared in the route is bound from the route. The route may already be
            // transformed, so the names are compared without separators.
            var isRouteParameter = routePattern?.Parameters
                .Any(parameter => parameter.Name.NormalizeQueryKey() == name.NormalizeQueryKey()) == true;

            return isRouteParameter || !IsReadFromString(type) ? null : new(name, HasExplicitName: false);
        }

        /// <summary>
        /// Determines whether ASP.NET Core binds the type from a string. Other types without an attribute are
        /// services, the body, or special types such as <see cref="HttpContext"/>.
        /// </summary>
        private static bool IsReadFromString(Type type)
        {
            type = type.IsArray ? type.GetElementType()! : type;
            type = Nullable.GetUnderlyingType(type) ?? type;

            if (type == typeof(string) || type == typeof(StringValues) || type == typeof(Uri) || type.IsEnum)
            {
                return true;
            }

            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);

            // BindAsync has precedence, and reads the request by itself
            return Array.Exists(methods, method => method.Name == "TryParse")
                && !Array.Exists(methods, method => method.Name == "BindAsync");
        }
    }

    /// <summary>
    /// A query string parameter of a Minimal API handler.
    /// </summary>
    /// <param name="Name">The query string key the handler binds.</param>
    /// <param name="HasExplicitName">Whether the key is set with <c>[FromQuery(Name = "...")]</c>.</param>
    internal sealed record HandlerQueryParameter(string Name, bool HasExplicitName);
}
