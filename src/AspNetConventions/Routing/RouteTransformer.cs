using System;
using System.Collections.Generic;
using System.Text;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Routing.Models;
using AspNetConventions.Routing.Parsers;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace AspNetConventions.Routing
{
    /// <summary>
    /// Provides utility methods for managing and transforming route templates across different endpoint types.
    /// </summary>
    /// <remarks>
    /// This static class handles route template extraction, case transformation, and parameter name transformation. 
    /// It serves as the central utility for applying naming conventions to route templates while preserving route functionality.
    /// </remarks>
    internal static class RouteTransformer
    {
        /// <summary>
        /// Gets the route template from the route model context, handling both MVC and Razor Page routes.
        /// </summary>
        /// <param name="model">The route model context containing route information.</param>
        /// <returns>The combined route template, or null if no template is found.</returns>
        internal static string? GetRouteTemplate(RouteModelContext model)
        {
            if (model.Identity.Kind == Core.Enums.RouteSourceKind.MinimalApi)
            {
                return model.RouteEndpointBuilder?.RoutePattern?.RawText;
            }

            IList<SelectorModel>? selectors = null;

            switch (model.Identity.Kind)
            {
                case Core.Enums.RouteSourceKind.MvcAction:
                    selectors = model.Action?.Controller?.Selectors;
                    break;

                case Core.Enums.RouteSourceKind.RazorPage:
                    selectors = model.Page?.Selectors;
                    break;
            }

            if (selectors == null)
            {
                return null;
            }

            AttributeRouteModel? baseRoute = null;

            for (int i = 0; i < selectors.Count; i++)
            {
                if (selectors[i].AttributeRouteModel != null)
                {
                    baseRoute = selectors[i].AttributeRouteModel;
                    break;
                }
            }

            var actionRoute = model.Selector?.AttributeRouteModel;
            var template = baseRoute?.Template;
            if (string.IsNullOrWhiteSpace(template) || actionRoute == null)
            {
                return template;
            }

            var combined = AttributeRouteModel.CombineAttributeRouteModel(baseRoute, actionRoute);

            return combined?.Template;
        }

        /// <summary>
        /// Transforms a route template by applying case conversion to static segments.
        /// </summary>
        /// <param name="template">The route template to transform.</param>
        /// <param name="caseConverter">The case converter to apply to static segments.</param>
        /// <returns>A transformed route template with each static segment converted to the specified case.</returns>
        internal static string TransformRouteTemplate(string template, ICaseConverter caseConverter)
        {
            if (string.IsNullOrWhiteSpace(template))
            {
                return template;
            }

            var slashPrefix = template.StartsWith('/') ? "/" : string.Empty;
            var segments = template.Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length == 0)
            {
                return template;
            }

            for (int i = 0; i < segments.Length; i++)
            {
                var segment = segments[i];

                // Skip parameters and token segments or invalid segments
                if (segment.StartsWith('{') || segment.StartsWith('[') ||
                    segment.IndexOf("..", StringComparison.Ordinal) > -1 ||
                    segment.IndexOf('~', StringComparison.Ordinal) > -1 ||
                    segment.IndexOf('\\', StringComparison.Ordinal) > -1)
                {
                    continue;
                }

                // If the segment contains a parameter, we need to convert only
                // the static parts while preserving the parameter syntax
                if (segment.IndexOf('{', StringComparison.Ordinal) > -1)
                {
                    segments[i] = ConvertSegmentPreservingParameters(segment, caseConverter);
                    continue;
                }

                segments[i] = caseConverter.Convert(segment);
            }

            return $"{slashPrefix}{string.Join("/", segments)}";
        }

        /// <summary>
        /// Applies parameter name transformation to the route parameters in the specified route template.
        /// </summary>
        /// <param name="template">The route template to transform parameter names.</param>
        /// <param name="modelContext">Route model context to create parameter contexts for evaluation.</param>
        /// <param name="options">The AspNetConventions options containing transformation rules.</param>
        /// <param name="cache">Optional cache for parameter transformation decisions to improve performance.</param>
        /// <param name="preservedNames">Parameter names to keep as written, if any.</param>
        /// <returns>A transformed route template with each parameter converted according to the configured case style.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="template"/> is null or whitespace.</exception>
        internal static string TransformRouteParameters(string template,
            RouteModelContext modelContext,
            AspNetConventionOptions options,
            Dictionary<RouteParameterContext, bool>? cache = null,
            HashSet<string>? preservedNames = null)
        {

            ArgumentException.ThrowIfNullOrWhiteSpace(template, "The \"template\" param can't be null or white space");

            var caseConverter = options.Route.GetCaseConverter();
            return RouteParameterPatterns.ForEachParam(template, (name, constraint) =>
            {
                // Create the route key
                var paramName = RouteParameterPatterns.CleanParameterName(name);
                if (preservedNames?.Contains(paramName) == true)
                {
                    return "{" + name + constraint + "}";
                }

                var parameterContext = new RouteParameterContext(modelContext, paramName);

                // Determine if parameter should be transformed
                if (cache == null || !cache.TryGetValue(parameterContext, out var shouldTransformParameter))
                {
                    shouldTransformParameter = options.Route.Hooks.ShouldTransformParameter
                        ?.Invoke(parameterContext) ?? true;

                    if (cache != null)
                    {
                        cache[parameterContext] = shouldTransformParameter;
                    }
                }

                // Convert only the bare name so catch-all (*) and optional (?) markers are kept as-is
                var transformed = shouldTransformParameter
                    ? name.Replace(paramName, caseConverter.Convert(paramName), StringComparison.Ordinal)
                    : name;

                return "{" + transformed + constraint + "}";
            });
        }

        /// <summary>
        /// Converts a route segment while preserving its parameter syntax.
        /// </summary>
        /// <param name="segment">The route segment to convert.</param>
        /// <param name="caseConverter">The case converter to use for converting static text.</param>
        /// <returns>The converted route segment.</returns>
        private static string ConvertSegmentPreservingParameters(string segment, ICaseConverter caseConverter)
        {
            if (string.IsNullOrEmpty(segment))
            {
                return segment;
            }

            var result = new StringBuilder();
            int currentIndex = 0;

            while (currentIndex < segment.Length)
            {
                int openBraceIndex = segment.IndexOf('{', currentIndex);

                // No more parameters
                if (openBraceIndex == -1)
                {
                    var remaining = segment.Substring(currentIndex);
                    result.Append(caseConverter.Convert(remaining));
                    break;
                }

                // Convert text before open brace
                if (openBraceIndex > currentIndex)
                {
                    var before = segment[currentIndex..openBraceIndex];
                    result.Append(caseConverter.Convert(before));
                }

                // Find closing
                int closeBraceIndex = segment.IndexOf('}', openBraceIndex);

                if (closeBraceIndex == -1)
                {
                    // Malformed route → just convert the rest safely
                    var remaining = segment.Substring(currentIndex);
                    result.Append(caseConverter.Convert(remaining));
                    break;
                }

                var parameter = segment.Substring(openBraceIndex, closeBraceIndex - openBraceIndex + 1);
                result.Append(parameter);

                currentIndex = closeBraceIndex + 1;
            }

            return result.ToString();
        }
    }
}
