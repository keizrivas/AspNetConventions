using System;
using System.Collections.Generic;
using System.IO;
using AspNetConventions.Configuration.Options.Route;

namespace AspNetConventions.Routing.Conventions
{
    /// <summary>
    /// Evaluates the options that exclude controllers and pages from the conventions.
    /// </summary>
    internal static class RouteExclusions
    {
        /// <summary>
        /// Determines whether a controller is excluded by its name or its area.
        /// </summary>
        public static bool IsExcluded(this ControllerRouteOptions options, string controllerName, string? area)
        {
            return ContainsOrdinalIgnoreCase(options.ExcludeControllers, controllerName)
                || (area != null && ContainsOrdinalIgnoreCase(options.ExcludeAreas, area));
        }

        /// <summary>
        /// Determines whether a page is excluded by its name or one of its folders.
        /// </summary>
        public static bool IsExcluded(this RazorPagesRouteOptions options, string viewEnginePath)
        {
            if (options.ExcludePages.Count > 0
                && ContainsOrdinalIgnoreCase(options.ExcludePages, Path.GetFileNameWithoutExtension(viewEnginePath)))
            {
                return true;
            }

            if (options.ExcludeFolders.Count > 0)
            {
                // All segments except the last are folder names
                var segments = viewEnginePath.Split('/');
                for (var i = 0; i < segments.Length - 1; i++)
                {
                    if (ContainsOrdinalIgnoreCase(options.ExcludeFolders, segments[i]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool ContainsOrdinalIgnoreCase(HashSet<string> set, string value)
        {
            foreach (var item in set)
            {
                if (string.Equals(item, value, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
