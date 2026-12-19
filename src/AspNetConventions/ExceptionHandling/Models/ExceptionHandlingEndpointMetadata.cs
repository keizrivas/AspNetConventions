using System;
using AspNetConventions.ExceptionHandling.Abstractions;

namespace AspNetConventions.ExceptionHandling.Models
{
    /// <summary>
    /// Endpoint metadata that carries the exception response writer configured for a Minimal API group.
    /// </summary>
    /// <param name="writer">The writer built from the group's own options.</param>
    /// <remarks>
    /// The exception handling middleware is global, so it uses this metadata to format errors with the
    /// options of the group that owns the failing endpoint rather than with another group's or MVC's options.
    /// </remarks>
    internal sealed class ExceptionHandlingEndpointMetadata(IExceptionResponseWriter writer)
    {
        /// <summary>
        /// Gets the exception response writer for the endpoint.
        /// </summary>
        public IExceptionResponseWriter Writer { get; } = writer ?? throw new ArgumentNullException(nameof(writer));
    }
}
