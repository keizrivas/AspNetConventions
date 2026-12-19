using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Routing.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace AspNetConventions.Routing.Transformation
{
    /// <summary>
    /// Transforms Minimal API endpoints to apply naming conventions.
    /// </summary>
    /// <param name="options">The convention options to apply.</param>
    /// <param name="groupPrefix">
    /// The prefix of the route group the endpoints belong to. Exclusion patterns are matched both
    /// against the full template and against the template relative to this prefix.
    /// </param>
    /// <remarks>
    /// This transformer applies configured route naming conventions to Minimal API endpoints.
    /// The route pattern is rewritten after ASP.NET Core has already bound the handler parameters
    /// to the original parameter names, so renamed route values are also exposed under their
    /// original names at request time. This keeps handler parameter binding working.
    /// </remarks>
    internal sealed class EndpointTransformer(AspNetConventionOptions options, string? groupPrefix = null)
    {
        private readonly AspNetConventionOptions _options = options ?? throw new ArgumentNullException(nameof(options));

        private readonly ICaseConverter _caseConverter = options.Route.GetCaseConverter();

        private readonly string _groupPrefix = NormalizeRoutePattern(groupPrefix);

        /// <summary>
        /// Transforms a route endpoint's pattern according to configured conventions.
        /// </summary>
        /// <param name="routeEndpointBuilder">The route endpoint builder to transform.</param>
        /// <returns>The transformed route pattern, or null if no transformation was applied.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="routeEndpointBuilder"/> is null.</exception>
        public RoutePattern? TransformRoutePattern(RouteEndpointBuilder routeEndpointBuilder)
        {
            ArgumentNullException.ThrowIfNull(routeEndpointBuilder);

            var modelContext = RouteModelContext.FromMinimalApi(routeEndpointBuilder);
            var template = RouteTransformer.GetRouteTemplate(modelContext);

            if (string.IsNullOrEmpty(template))
            {
                return null;
            }

            // Skip templates that exceed the configured maximum length
            if (template.Length > _options.Route.MaxRouteTemplateLength)
            {
                return null;
            }

            // Skip excluded route patterns (supports * wildcard)
            if (IsExcludedRoute(template))
            {
                return null;
            }

            // Skip endpoints with excluded tags
            if (HasExcludedTag(routeEndpointBuilder))
            {
                return null;
            }

            var transformParameters = _options.Route.MinimalApi.TransformRouteParameters;
            var newTemplate = RouteTransformer.TransformRouteTemplate(template, _caseConverter);

            // Transformation decisions for this endpoint's parameters, shared by the raw
            // template and the pattern segments so both stay consistent.
            var parameterDecisions = new Dictionary<RouteParameterContext, bool>();

            // Parameters bound with an explicit [FromRoute(Name = "...")] keep their name.
            if (transformParameters && _options.Route.MinimalApi.PreserveExplicitBindingNames)
            {
                var explicitNames = GetExplicitRouteBindingNames(routeEndpointBuilder);
                foreach (var parameter in routeEndpointBuilder.RoutePattern.Parameters)
                {
                    if (explicitNames.Contains(parameter.Name))
                    {
                        parameterDecisions[new RouteParameterContext(modelContext, parameter.Name)] = false;
                    }
                }
            }

            // Transform parameters in route
            if (transformParameters)
            {
                newTemplate = RouteTransformer.TransformRouteParameters(
                    newTemplate,
                    modelContext,
                    _options,
                    parameterDecisions);
            }

            var renamedParameters = new List<KeyValuePair<string, string>>();
            var renamedParts = new Dictionary<string, RoutePatternParameterPart>(StringComparer.OrdinalIgnoreCase);
            var segments = new List<RoutePatternPathSegment>();
            foreach (var segment in routeEndpointBuilder.RoutePattern.PathSegments)
            {
                var newParts = new List<RoutePatternPart>();
                foreach (var part in segment.Parts)
                {
                    if (part is RoutePatternLiteralPart literal)
                    {
                        newParts.Add(RoutePatternFactory.LiteralPart(_caseConverter.Convert(literal.Content)));
                    }
                    else if (part is RoutePatternParameterPart parameterPart && transformParameters)
                    {
                        // Determine if parameter should be transformed
                        var parameterContext = new RouteParameterContext(modelContext, parameterPart.Name);

                        if (!parameterDecisions.TryGetValue(parameterContext, out var shouldTransformParameter))
                        {
                            shouldTransformParameter = _options.Route.Hooks.ShouldTransformParameter
                                ?.Invoke(parameterContext) ?? true;

                            parameterDecisions[parameterContext] = shouldTransformParameter;
                        }

                        if (!shouldTransformParameter)
                        {
                            newParts.Add(part);
                            continue;
                        }

                        var transformedName = _caseConverter.Convert(parameterPart.Name);
                        var transformedPart = RoutePatternFactory.ParameterPart(
                            transformedName,
                            parameterPart.Default,
                            parameterPart.ParameterKind,
                            parameterPart.ParameterPolicies);
                        newParts.Add(transformedPart);

                        // Route values are case-insensitive, so only a real rename needs an alias.
                        if (!string.Equals(transformedName, parameterPart.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            renamedParameters.Add(new(parameterPart.Name, transformedName));
                            renamedParts[parameterPart.Name] = transformedPart;
                        }
                    }
                    else
                    {
                        newParts.Add(part);
                    }
                }

                segments.Add(RoutePatternFactory.Segment(newParts));
            }

            if (segments.Count == 0)
            {
                return null;
            }

            var newPattern = RoutePatternFactory.Pattern(newTemplate, segments);

            // If pattern unchanged, return original
            if (newPattern == null || string.Equals(template, newPattern.RawText, StringComparison.Ordinal))
            {
                return null;
            }

            _options.Route.Hooks.BeforeRouteTransform?.Invoke(template, modelContext);
            routeEndpointBuilder.RoutePattern = newPattern;
            AddRouteValueAliases(routeEndpointBuilder, renamedParameters);

            // Let API descriptions (OpenAPI) report the renamed parameters under their new names.
            if (renamedParts.Count > 0)
            {
                routeEndpointBuilder.Metadata.Add(new RenamedRouteParametersMetadata(renamedParts));
            }

            _options.Route.Hooks.AfterRouteTransform?.Invoke(newTemplate, template, modelContext);

            return newPattern;
        }

        /// <summary>
        /// Wraps the endpoint's request delegate so that every renamed route value is also available
        /// under its original name.
        /// </summary>
        /// <remarks>
        /// ASP.NET Core generates the parameter binding code for a Minimal API handler from the original
        /// route pattern, before endpoint conventions run. The generated code reads route values by the
        /// original parameter names, so the renamed values must be exposed under those names too.
        /// </remarks>
        private static void AddRouteValueAliases(
            RouteEndpointBuilder routeEndpointBuilder,
            List<KeyValuePair<string, string>> renamedParameters)
        {
            var next = routeEndpointBuilder.RequestDelegate;
            if (renamedParameters.Count == 0 || next == null)
            {
                return;
            }

            var aliases = renamedParameters.ToArray();
            routeEndpointBuilder.RequestDelegate = context =>
            {
                var routeValues = context.Request.RouteValues;
                foreach (var (originalName, transformedName) in aliases)
                {
                    if (!routeValues.ContainsKey(originalName)
                        && routeValues.TryGetValue(transformedName, out var value))
                    {
                        routeValues[originalName] = value;
                    }
                }

                return next(context);
            };
        }

        /// <summary>
        /// Collects the route parameter names that a handler binds with an explicit
        /// <c>[FromRoute(Name = "...")]</c>, including properties of <c>[AsParameters]</c> types.
        /// </summary>
        private static HashSet<string> GetExplicitRouteBindingNames(RouteEndpointBuilder routeEndpointBuilder)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var metadata in routeEndpointBuilder.Metadata)
            {
                switch (metadata)
                {
                    case IFromRouteMetadata { Name.Length: > 0 } fromRoute:
                        names.Add(fromRoute.Name!);
                        break;

                    // Minimal API handlers expose their MethodInfo as endpoint metadata.
                    // Parameter attributes are not surfaced as metadata, so read them here.
                    case MethodInfo method:
                        foreach (var parameter in method.GetParameters())
                        {
                            AddExplicitName(names, parameter);

                            if (parameter.IsDefined(typeof(AsParametersAttribute), inherit: false))
                            {
                                AddExplicitNames(names, parameter.ParameterType);
                            }
                        }
                        break;
                }
            }

            return names;
        }

        private static void AddExplicitNames(HashSet<string> names, Type type)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                AddExplicitName(names, property);
            }

            foreach (var constructor in type.GetConstructors())
            {
                foreach (var parameter in constructor.GetParameters())
                {
                    AddExplicitName(names, parameter);
                }
            }
        }

        private static void AddExplicitName(HashSet<string> names, ICustomAttributeProvider provider)
        {
            foreach (var attribute in provider.GetCustomAttributes(inherit: true))
            {
                if (attribute is IFromRouteMetadata { Name.Length: > 0 } fromRoute)
                {
                    names.Add(fromRoute.Name!);
                }
            }
        }

        /// <summary>
        /// Determines whether the endpoint has one of the configured excluded tags.
        /// </summary>
        private bool HasExcludedTag(RouteEndpointBuilder routeEndpointBuilder)
        {
            if (_options.Route.MinimalApi.ExcludeTags.Count == 0)
            {
                return false;
            }

            foreach (var metadata in routeEndpointBuilder.Metadata)
            {
                if (metadata is not ITagsMetadata tagsMetadata)
                {
                    continue;
                }

                foreach (var tag in tagsMetadata.Tags)
                {
                    foreach (var excluded in _options.Route.MinimalApi.ExcludeTags)
                    {
                        if (string.Equals(excluded, tag, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Determines whether the template matches one of the configured exclusion patterns.
        /// </summary>
        /// <remarks>
        /// Leading and trailing slashes are ignored. A pattern matches either the full template
        /// (including the group prefix) or the template relative to the group prefix, so both
        /// <c>"/metrics/*"</c> and <c>"api/metrics/*"</c> match <c>api/metrics/RequestCount</c>
        /// in a group created with the <c>"api"</c> prefix.
        /// </remarks>
        private bool IsExcludedRoute(string template)
        {
            if (_options.Route.MinimalApi.ExcludeRoutePatterns.Count == 0)
            {
                return false;
            }

            var fullTemplate = NormalizeRoutePattern(template);
            var relativeTemplate = GetRelativeTemplate(fullTemplate);

            foreach (var pattern in _options.Route.MinimalApi.ExcludeRoutePatterns)
            {
                var normalizedPattern = NormalizeRoutePattern(pattern);

                if (MatchesRoutePattern(fullTemplate, normalizedPattern)
                    || (relativeTemplate != null && MatchesRoutePattern(relativeTemplate, normalizedPattern)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Gets the template relative to the group prefix, or null when there is no prefix to remove.
        /// </summary>
        private string? GetRelativeTemplate(string fullTemplate)
        {
            if (_groupPrefix.Length == 0)
            {
                return null;
            }

            if (string.Equals(fullTemplate, _groupPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            return fullTemplate.Length > _groupPrefix.Length
                && fullTemplate[_groupPrefix.Length] == '/'
                && fullTemplate.StartsWith(_groupPrefix, StringComparison.OrdinalIgnoreCase)
                    ? fullTemplate[(_groupPrefix.Length + 1)..]
                    : null;
        }

        /// <summary>
        /// Removes the leading <c>~</c> and surrounding slashes from a route pattern.
        /// </summary>
        private static string NormalizeRoutePattern(string? pattern)
        {
            return string.IsNullOrWhiteSpace(pattern)
                ? string.Empty
                : pattern.Trim().TrimStart('~').Trim('/');
        }

        /// <summary>
        /// Matches a route template against a pattern that may contain <c>*</c> wildcards.
        /// </summary>
        private static bool MatchesRoutePattern(string template, string pattern)
        {
            if (!pattern.Contains('*', StringComparison.Ordinal))
            {
                return string.Equals(template, pattern, StringComparison.OrdinalIgnoreCase);
            }

            var regexPattern = "^" + Regex.Escape(pattern).Replace(@"\*", ".*", StringComparison.Ordinal) + "$";
            return Regex.IsMatch(template, regexPattern, RegexOptions.IgnoreCase);
        }
    }
}
