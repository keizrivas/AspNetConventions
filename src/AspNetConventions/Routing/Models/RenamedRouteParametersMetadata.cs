using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Routing.Patterns;

namespace AspNetConventions.Routing.Models
{
    /// <summary>
    /// Endpoint metadata that records the route parameters a Minimal API endpoint had renamed by the
    /// route conventions.
    /// </summary>
    /// <param name="parameters">The renamed parameters, keyed by their original name.</param>
    /// <remarks>
    /// ASP.NET Core describes a Minimal API handler's parameters from the handler's own parameter names,
    /// while the path comes from the renamed route pattern. This metadata lets the API description
    /// provider reconcile the two.
    /// </remarks>
    internal sealed class RenamedRouteParametersMetadata(IReadOnlyDictionary<string, RoutePatternParameterPart> parameters)
    {
        /// <summary>
        /// Gets the renamed route parameters, keyed by their original (case-insensitive) name.
        /// Each value is the parameter as it appears in the transformed route pattern.
        /// </summary>
        public IReadOnlyDictionary<string, RoutePatternParameterPart> Parameters { get; }
            = parameters ?? throw new ArgumentNullException(nameof(parameters));
    }
}
