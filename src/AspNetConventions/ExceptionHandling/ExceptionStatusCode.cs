using System;
using System.Net;

namespace AspNetConventions.ExceptionHandling
{
    /// <summary>
    /// The rule for the HTTP status codes an exception can be mapped to.
    /// </summary>
    /// <remarks>
    /// Shared by <c>Map</c>, the default status code and the exception descriptors, so all of them accept the same codes.
    /// </remarks>
    internal static class ExceptionStatusCode
    {
        /// <summary>
        /// Gets why the status code cannot be used for an exception response.
        /// </summary>
        /// <param name="statusCode">The status code to check.</param>
        /// <returns>The reason, or <see langword="null"/> when the status code is valid.</returns>
        internal static string? GetRejectionReason(HttpStatusCode statusCode)
        {
            return (int)statusCode switch
            {
                204 or 205 or 304 =>
                    "Responses with the status codes 204, 205 and 304 cannot carry an error body, so the client would " +
                    "not see the error. If 204 is intended, catch the exception and return NoContent() instead.",
                < 200 or > 599 => "The status code of an exception response must be between 200 and 599.",
                _ => null,
            };
        }

        /// <summary>
        /// Throws when the status code cannot be used for an exception response.
        /// </summary>
        /// <param name="statusCode">The status code to check.</param>
        /// <param name="source">The setting that received the status code, used in the message.</param>
        /// <param name="paramName">The name of the parameter that received the status code.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when the status code is not valid.</exception>
        internal static void ThrowIfInvalid(HttpStatusCode statusCode, string source, string paramName)
        {
            if (GetRejectionReason(statusCode) is string reason)
            {
                throw new ArgumentOutOfRangeException(
                    paramName,
                    (int)statusCode,
                    $"{source} does not accept the status code {(int)statusCode}. {reason}");
            }
        }
    }
}
