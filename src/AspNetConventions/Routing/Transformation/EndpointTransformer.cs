using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Extensions;
using AspNetConventions.Routing.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace AspNetConventions.Routing.Transformation
{
    /// <summary>
    /// Transforms Minimal API endpoints to apply naming conventions.
    /// </summary>
    /// <param name="options">The convention options to apply.</param>
    /// <remarks>
    /// This transformer applies configured route naming conventions to Minimal API endpoints.
    /// The route pattern is rewritten after ASP.NET Core has already bound the handler parameters
    /// to the original parameter names, so renamed route values are also exposed under their
    /// original names at request time. This keeps handler parameter binding working.
    /// </remarks>
    internal sealed class EndpointTransformer(AspNetConventionOptions options)
    {
        private readonly AspNetConventionOptions _options = options ?? throw new ArgumentNullException(nameof(options));

        private readonly ICaseConverter _caseConverter = options.Route.GetCaseConverter();

        /// <summary>
        /// Binds the query string parameters of the endpoint from their transformed names.
        /// </summary>
        /// <param name="routeEndpointBuilder">The route endpoint builder to transform.</param>
        public void TransformQueryParameters(RouteEndpointBuilder routeEndpointBuilder)
        {
            ArgumentNullException.ThrowIfNull(routeEndpointBuilder);

            // A nested group is processed first, and its options win
            if (HasParameterNames(routeEndpointBuilder))
            {
                return;
            }

            var modelContext = RouteModelContext.FromMinimalApi(routeEndpointBuilder);
            var handler = routeEndpointBuilder.Metadata.OfType<MethodInfo>().LastOrDefault();

            if (!_options.Route.MinimalApi.TransformParameterNames
                || handler == null
                || routeEndpointBuilder.RequestDelegate is not { } next
                || IsExcluded(routeEndpointBuilder, RouteTransformer.GetRouteTemplate(modelContext) ?? string.Empty))
            {
                KeepParameterNames(routeEndpointBuilder);
                return;
            }

            var parameters = HandlerQueryParameters.Get(handler, routeEndpointBuilder.RoutePattern).ToArray();
            var renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // Two parameters must not end up reading the same key: the second one keeps its name
            bool IsTaken(string transformedName, string name) =>
                parameters.Any(other => string.Equals(other.Name, transformedName, StringComparison.OrdinalIgnoreCase))
                || renamed.Any(item => string.Equals(item.Value, transformedName, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(item.Key, name, StringComparison.OrdinalIgnoreCase));

            foreach (var parameter in parameters)
            {
                // A name made only of separators, such as "_", has no transformed form
                if ((parameter.HasExplicitName && _options.Route.MinimalApi.PreserveExplicitBindingNames)
                    || parameter.Name.NormalizeQueryKey().Length == 0)
                {
                    continue;
                }

                var transformedName = _caseConverter.Convert(parameter.Name);

                // Query string keys are case-insensitive, so only a real rename needs an alias
                if (!string.IsNullOrEmpty(transformedName)
                    && !string.Equals(transformedName, parameter.Name, StringComparison.OrdinalIgnoreCase)
                    && !IsTaken(transformedName, parameter.Name)
                    && _options.Route.Hooks.ShouldTransformParameter
                        ?.Invoke(new RouteParameterContext(modelContext, parameter.Name)) != false)
                {
                    renamed[parameter.Name] = transformedName;
                }
            }

            routeEndpointBuilder.Metadata.Add(new RenamedQueryParametersMetadata(renamed));

            if (renamed.Count == 0)
            {
                return;
            }

            routeEndpointBuilder.RequestDelegate = async context =>
            {
                var features = context.Features;
                var original = features.Get<IQueryFeature>();
                features.Set<IQueryFeature>(new AliasedQueryFeature(original ?? new QueryFeature(features), renamed));

                try
                {
                    await next(context).ConfigureAwait(false);
                }
                finally
                {
                    features.Set(original);
                }
            };
        }

        /// <summary>
        /// Determines whether a nested group already decided the parameter names of the endpoint.
        /// </summary>
        /// <param name="routeEndpointBuilder">The route endpoint builder to check.</param>
        public static bool HasParameterNames(RouteEndpointBuilder routeEndpointBuilder)
        {
            ArgumentNullException.ThrowIfNull(routeEndpointBuilder);

            return routeEndpointBuilder.Metadata.OfType<RenamedQueryParametersMetadata>().Any();
        }

        /// <summary>
        /// Keeps the parameter names written in the handler, also when an enclosing group transforms them.
        /// </summary>
        /// <param name="routeEndpointBuilder">The route endpoint builder to mark.</param>
        public static void KeepParameterNames(RouteEndpointBuilder routeEndpointBuilder)
        {
            ArgumentNullException.ThrowIfNull(routeEndpointBuilder);

            if (!HasParameterNames(routeEndpointBuilder))
            {
                routeEndpointBuilder.Metadata.Add(new RenamedQueryParametersMetadata(new Dictionary<string, string>()));
            }
        }

        /// <summary>
        /// Transforms a route endpoint's pattern according to configured conventions.
        /// </summary>
        /// <param name="routeEndpointBuilder">The route endpoint builder to transform.</param>
        /// <param name="keepParameterNames">
        /// Whether to transform only the literal segments, because a nested group already decided the parameter names.
        /// </param>
        /// <returns>The transformed route pattern, or null if no transformation was applied.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="routeEndpointBuilder"/> is null.</exception>
        public RoutePattern? TransformRoutePattern(
            RouteEndpointBuilder routeEndpointBuilder,
            bool keepParameterNames = false)
        {
            ArgumentNullException.ThrowIfNull(routeEndpointBuilder);

            var modelContext = RouteModelContext.FromMinimalApi(routeEndpointBuilder);
            var template = RouteTransformer.GetRouteTemplate(modelContext);

            if (string.IsNullOrEmpty(template))
            {
                return null;
            }

            if (IsExcluded(routeEndpointBuilder, template))
            {
                return null;
            }

            var transformParameters = _options.Route.MinimalApi.TransformParameterNames && !keepParameterNames;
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
                        var transformedPart = RenameParameter(parameterPart, transformedName);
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
        /// Creates a copy of a route parameter with another name.
        /// </summary>
        /// <remarks>
        /// <see cref="RoutePatternFactory"/> has no way to create a <c>{**name}</c> parameter, which keeps the slashes
        /// of its value in generated links, other than parsing it.
        /// </remarks>
        private static RoutePatternParameterPart RenameParameter(RoutePatternParameterPart parameter, string name)
        {
            if (parameter.EncodeSlashes)
            {
                return RoutePatternFactory.ParameterPart(
                    name,
                    parameter.Default,
                    parameter.ParameterKind,
                    parameter.ParameterPolicies);
            }

            var defaults = new RouteValueDictionary();
            if (parameter.Default != null)
            {
                defaults[name] = parameter.Default;
            }

            // Constraints written in the route are parsed again, with their braces escaped as in a route template
            var constraints = string.Concat(parameter.ParameterPolicies
                .Where(policy => policy.Content != null)
                .Select(policy => ":" + policy.Content!
                    .Replace("{", "{{", StringComparison.Ordinal)
                    .Replace("}", "}}", StringComparison.Ordinal)));

            var policies = new RouteValueDictionary();
            var policyObjects = parameter.ParameterPolicies
                .Where(policy => policy.ParameterPolicy != null)
                .Select(policy => policy.ParameterPolicy!)
                .ToArray();

            if (policyObjects.Length > 0)
            {
                policies[name] = policyObjects;
            }

            return RoutePatternFactory.Parse("{**" + name + constraints + "}", defaults, policies).Parameters[0];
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
        private bool IsExcluded(RouteEndpointBuilder routeEndpointBuilder, string template)
        {
            // Too long, or excluded by route pattern (supports * wildcard) or by tag
            return template.Length > _options.Route.MaxRouteTemplateLength
                || IsExcludedRoute(template)
                || HasExcludedTag(routeEndpointBuilder);
        }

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
        /// Leading and trailing slashes are ignored. Patterns match the full template, including
        /// the prefixes of every enclosing group: <c>"api/metrics/*"</c> matches
        /// <c>api/metrics/RequestCount</c>, and <c>"*/metrics/*"</c> matches it under any prefix.
        /// </remarks>
        private bool IsExcludedRoute(string template)
        {
            if (_options.Route.MinimalApi.ExcludeRoutePatterns.Count == 0)
            {
                return false;
            }

            var fullTemplate = NormalizeRoutePattern(template);

            foreach (var pattern in _options.Route.MinimalApi.ExcludeRoutePatterns)
            {
                var normalizedPattern = NormalizeRoutePattern(pattern);

                if (MatchesRoutePattern(fullTemplate, normalizedPattern))
                {
                    return true;
                }
            }

            return false;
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
