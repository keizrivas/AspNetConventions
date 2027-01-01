using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;

namespace AspNetConventions.Http.Services
{
    /// <summary>
    /// A value that an endpoint binds from the request: a parameter, a bound property or the body.
    /// </summary>
    /// <param name="Name">The CLR name, or null for the body of a Minimal API endpoint.</param>
    /// <param name="BinderName">The name used in the request, or null if it is the CLR one.</param>
    /// <param name="Type">The type of the value.</param>
    internal sealed record BoundValue(string? Name, string? BinderName, Type Type)
    {
        /// <summary>
        /// Gets the values bound by the endpoint of a request, the body first.
        /// </summary>
        public static IReadOnlyList<BoundValue> GetAll(HttpContext httpContext)
        {
            // The exception handler middleware clears the endpoint
            var endpoint = httpContext.GetEndpoint()
                ?? httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint;

            if (endpoint is null)
            {
                return [];
            }

            var values = new List<BoundValue>();

            if (endpoint.Metadata.GetMetadata<ActionDescriptor>() is { } action)
            {
                AddParameters(values, action.Parameters);
                AddParameters(values, action.BoundProperties);

                if (action is CompiledPageActionDescriptor page)
                {
                    foreach (var handler in page.HandlerMethods)
                    {
                        foreach (var parameter in handler.Parameters)
                        {
                            AddParameter(values, parameter);
                        }
                    }
                }

                return values;
            }

            if (endpoint.Metadata.GetMetadata<IAcceptsMetadata>()?.RequestType is { } requestType)
            {
                values.Add(new BoundValue(null, null, requestType));
            }

            if (endpoint.Metadata.GetMetadata<MethodInfo>() is { } handlerMethod)
            {
                var services = httpContext.RequestServices.GetService<IServiceProviderIsService>();
                foreach (var parameter in handlerMethod.GetParameters())
                {
                    if (parameter.Name is not null && services?.IsService(parameter.ParameterType) != true)
                    {
                        values.Add(new BoundValue(parameter.Name, GetBinderName(parameter), parameter.ParameterType));
                    }
                }
            }

            return values;
        }

        private static void AddParameters(List<BoundValue> values, IList<ParameterDescriptor> parameters)
        {
            foreach (var parameter in parameters)
            {
                AddParameter(values, parameter);
            }
        }

        private static void AddParameter(List<BoundValue> values, ParameterDescriptor parameter)
        {
            var source = parameter.BindingInfo?.BindingSource;
            if (source == BindingSource.Services || source == BindingSource.Special)
            {
                return;
            }

            var value = new BoundValue(parameter.Name, parameter.BindingInfo?.BinderModelName, parameter.ParameterType);
            values.Insert(source == BindingSource.Body ? 0 : values.Count, value);
        }

        private static string? GetBinderName(ParameterInfo parameter)
        {
            foreach (var attribute in parameter.GetCustomAttributes(inherit: true))
            {
                if (attribute is IModelNameProvider provider)
                {
                    return provider.Name;
                }
            }

            return null;
        }

        /// <summary>
        /// Determines whether a type is a dictionary, so the next segment of a JSON path is a key.
        /// </summary>
        public static bool IsDictionary(Type type) => GetDictionaryType(type) is not null;

        /// <summary>
        /// Gets the types that an index of <paramref name="type"/> can return.
        /// </summary>
        /// <remarks>
        /// MVC validates a dictionary as a list of pairs, so its paths look like <c>Prices[0].Value.Amount</c>.
        /// </remarks>
        public static IEnumerable<Type> GetElementTypes(Type type)
        {
            if (GetDictionaryType(type) is { } dictionary)
            {
                var arguments = dictionary.GetGenericArguments();
                return [arguments[1], typeof(KeyValuePair<,>).MakeGenericType(arguments)];
            }

            return type != typeof(string) && FindInterface(type, typeof(IEnumerable<>)) is { } enumerable
                ? enumerable.GetGenericArguments()
                : [];
        }

        private static Type? GetDictionaryType(Type type)
            => FindInterface(type, typeof(IDictionary<,>)) ?? FindInterface(type, typeof(IReadOnlyDictionary<,>));

        private static Type? FindInterface(Type type, Type definition)
        {
            if (IsMatch(type))
            {
                return type;
            }

            foreach (var candidate in type.GetInterfaces())
            {
                if (IsMatch(candidate))
                {
                    return candidate;
                }
            }

            return null;

            bool IsMatch(Type candidate)
                => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == definition;
        }
    }
}
