using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AspNetConventions.Routing.Models;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace AspNetConventions.Routing.Providers
{
    /// <summary>
    /// Corrects the API descriptions of Minimal API endpoints whose route or query parameters were renamed by the
    /// route conventions, so OpenAPI documents describe them under their new names.
    /// </summary>
    /// <param name="services">The application service provider.</param>
    /// <remarks>
    /// <para>
    /// ASP.NET Core describes a Minimal API endpoint's path from its (renamed) route pattern, but its
    /// parameters from the handler's own parameter names. A handler parameter <c>orderId</c> no longer
    /// matches the renamed segment <c>{order-id}</c>, so it is described as a query string parameter and the
    /// path placeholder has no parameter at all. Tools that read the OpenAPI document (Swagger UI, Scalar)
    /// then send requests such as <c>/orders/{order-id}?orderId=1</c>.
    /// </para>
    /// <para>
    /// This provider runs after the built-in Minimal API provider and, for endpoints carrying
    /// <see cref="RenamedRouteParametersMetadata"/>, renames each affected parameter and moves it to the path.
    /// Because every common OpenAPI generator (Swashbuckle, Microsoft.AspNetCore.OpenApi, NSwag) reads
    /// ApiExplorer, they all pick up the correction. Controllers and Razor Pages are never modified.
    /// </para>
    /// </remarks>
    internal sealed class ConventionApiDescriptionProvider(IServiceProvider services) : IApiDescriptionProvider
    {
        private readonly IInlineConstraintResolver? _constraintResolver = services.GetService<IInlineConstraintResolver>();

        /// <summary>
        /// Gets the provider order. The built-in Minimal API provider uses -1100; this provider runs after it.
        /// </summary>
        public int Order => -1000;

        /// <inheritdoc/>
        public void OnProvidersExecuting(ApiDescriptionProviderContext context)
        {
        }

        /// <inheritdoc/>
        public void OnProvidersExecuted(ApiDescriptionProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            foreach (var description in context.Results)
            {
                var actionDescriptor = description.ActionDescriptor;

                // MVC and Razor Pages describe their own route parameters correctly.
                if (actionDescriptor is ControllerActionDescriptor or PageActionDescriptor)
                {
                    continue;
                }

                var metadata = actionDescriptor.EndpointMetadata;
                if (metadata == null)
                {
                    continue;
                }

                // Last registered wins, as with EndpointMetadataCollection.GetMetadata<T>()
                RenamedRouteParametersMetadata? renamed = null;
                RenamedQueryParametersMetadata? renamedQuery = null;
                MethodInfo? handler = null;
                for (var i = metadata.Count - 1; i >= 0; i--)
                {
                    switch (metadata[i])
                    {
                        case RenamedRouteParametersMetadata item when renamed == null:
                            renamed = item;
                            break;
                        case RenamedQueryParametersMetadata item when renamedQuery == null:
                            renamedQuery = item;
                            break;
                        case MethodInfo item when handler == null:
                            handler = item;
                            break;
                    }
                }

                if (renamed != null)
                {
                    RenameParameters(description, renamed, handler);
                }

                if (renamedQuery != null)
                {
                    RenameQueryParameters(description, renamedQuery);
                }
            }
        }

        private void RenameParameters(
            ApiDescription description,
            RenamedRouteParametersMetadata renamed,
            MethodInfo? handler)
        {
            foreach (var parameter in description.ParameterDescriptions)
            {
                if (parameter.Name == null
                    || !IsRouteCandidate(parameter)
                    || !renamed.Parameters.TryGetValue(parameter.Name, out var routeParameter))
                {
                    continue;
                }

                // A parameter explicitly bound from the query string is not the route parameter.
                if (parameter.Source == BindingSource.Query && IsExplicitQueryParameter(handler, parameter.Name))
                {
                    continue;
                }

                // Never produce two parameters with the same name.
                if (HasOtherParameterNamed(description.ParameterDescriptions, parameter, routeParameter.Name))
                {
                    continue;
                }

                var routeInfo = CreateRouteInfo(routeParameter);
                parameter.Name = routeParameter.Name;
                parameter.Source = BindingSource.Path;
                parameter.RouteInfo = routeInfo;
                parameter.IsRequired = !routeInfo.IsOptional;
            }
        }

        private static void RenameQueryParameters(ApiDescription description, RenamedQueryParametersMetadata renamed)
        {
            foreach (var parameter in description.ParameterDescriptions)
            {
                // A path parameter can have the same name as a query string one
                if (parameter.Name != null
                    && parameter.Source == BindingSource.Query
                    && renamed.Parameters.TryGetValue(parameter.Name, out var name)
                    && !description.ParameterDescriptions.Any(other => other.Source == BindingSource.Query
                        && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase)))
                {
                    parameter.Name = name;
                }
            }
        }

        private static bool IsRouteCandidate(ApiParameterDescription parameter)
        {
            return parameter.Source == BindingSource.Path || parameter.Source == BindingSource.Query;
        }

        private static bool HasOtherParameterNamed(
            IList<ApiParameterDescription> parameters,
            ApiParameterDescription except,
            string name)
        {
            for (var i = 0; i < parameters.Count; i++)
            {
                var other = parameters[i];
                if (!ReferenceEquals(other, except)
                    && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsExplicitQueryParameter(MethodInfo? handler, string name)
        {
            if (handler == null)
            {
                return false;
            }

            foreach (var parameter in handler.GetParameters())
            {
                foreach (var attribute in parameter.GetCustomAttributes(inherit: true))
                {
                    if (attribute is IFromQueryMetadata fromQuery)
                    {
                        if (string.Equals(fromQuery.Name ?? parameter.Name, name, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }

                        break;
                    }
                }
            }

            return false;
        }

        private ApiParameterRouteInfo CreateRouteInfo(RoutePatternParameterPart routeParameter)
        {
            var constraints = new List<IRouteConstraint>();
            foreach (var policy in routeParameter.ParameterPolicies)
            {
                if (policy.ParameterPolicy is IRouteConstraint constraint)
                {
                    constraints.Add(constraint);
                }
                else if (policy.Content != null && ResolveConstraint(policy.Content) is { } resolved)
                {
                    constraints.Add(resolved);
                }
            }

            return new ApiParameterRouteInfo
            {
                Constraints = constraints,
                DefaultValue = routeParameter.Default,
                IsOptional = routeParameter.IsOptional || routeParameter.Default != null,
            };
        }

        private IRouteConstraint? ResolveConstraint(string content)
        {
            try
            {
                return _constraintResolver?.ResolveConstraint(content);
            }
            catch (InvalidOperationException)
            {
                // Unknown or malformed constraint: describe the parameter without it.
                return null;
            }
        }
    }
}
