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
            var segments = SplitSegments(template);

            if (segments.Count == 0)
            {
                return template;
            }

            for (int i = 0; i < segments.Count; i++)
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
        /// <returns>A transformed route template with each parameter converted according to the configured case style.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="template"/> is null or whitespace.</exception>
        internal static string TransformRouteParameters(string template,
            RouteModelContext modelContext,
            AspNetConventionOptions options,
            Dictionary<RouteParameterContext, bool>? cache = null)
        {

            ArgumentException.ThrowIfNullOrWhiteSpace(template, "The \"template\" param can't be null or white space");

            var caseConverter = options.Route.GetCaseConverter();
            return RenameRouteParameters(template, paramName =>
            {
                // Create the route key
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

                return shouldTransformParameter
                    ? caseConverter.Convert(paramName)
                    : paramName;
            });
        }

        /// <summary>
        /// Renames the route parameters of a template, keeping catch-all (*) and optional (?) markers and constraints.
        /// </summary>
        /// <param name="template">The route template.</param>
        /// <param name="rename">Returns the new name of a parameter, given its name without markers.</param>
        /// <returns>The route template with its parameters renamed.</returns>
        internal static string RenameRouteParameters(string template, Func<string, string> rename)
        {
            return RouteParameterPatterns.ForEachParam(template, (name, constraint) =>
            {
                var paramName = RouteParameterPatterns.CleanParameterName(name);

                return "{" + name.Replace(paramName, rename(paramName), StringComparison.Ordinal) + constraint + "}";
            });
        }

        /// <summary>
        /// Splits a template into its non-empty segments, ignoring slashes inside parameter constraints.
        /// </summary>
        private static List<string> SplitSegments(string template)
        {
            var segments = new List<string>();
            var start = 0;
            var index = 0;

            while (index < template.Length)
            {
                if (template[index] == '{')
                {
                    var end = FindParameterEnd(template, index);
                    index = end == -1 ? index + 1 : end + 1;
                    continue;
                }

                if (template[index] == '/')
                {
                    if (index > start)
                    {
                        segments.Add(template[start..index]);
                    }

                    start = index + 1;
                }

                index++;
            }

            if (start < template.Length)
            {
                segments.Add(template[start..]);
            }

            return segments;
        }

        /// <summary>
        /// Finds the brace that closes a route parameter, skipping the escaped braces ({{ and }}) of its constraints.
        /// </summary>
        /// <returns>The index of the closing brace, or -1 when there is none.</returns>
        private static int FindParameterEnd(string template, int openBraceIndex)
        {
            for (var i = openBraceIndex + 1; i < template.Length; i++)
            {
                if (template[i] is not ('{' or '}'))
                {
                    continue;
                }

                if (i + 1 < template.Length && template[i + 1] == template[i])
                {
                    i++;
                }
                else if (template[i] == '}')
                {
                    return i;
                }
            }

            return -1;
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
                int closeBraceIndex = FindParameterEnd(segment, openBraceIndex);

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
