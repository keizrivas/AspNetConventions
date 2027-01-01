using System;
using System.Collections.Generic;

namespace AspNetConventions.Routing.Models
{
    /// <summary>
    /// Endpoint metadata that records the query string parameters a Minimal API endpoint had renamed by the
    /// route conventions.
    /// </summary>
    /// <param name="parameters">The new names, keyed by the (case-insensitive) name the handler binds.</param>
    /// <remarks>
    /// It is present, even if empty, on every endpoint whose parameter names were already decided by a group, so
    /// an enclosing group doesn't change them.
    /// </remarks>
    internal sealed class RenamedQueryParametersMetadata(IReadOnlyDictionary<string, string> parameters)
    {
        /// <summary>
        /// Gets the new names, keyed by the name the handler binds.
        /// </summary>
        public IReadOnlyDictionary<string, string> Parameters { get; }
            = parameters ?? throw new ArgumentNullException(nameof(parameters));
    }
}
