using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace AspNetConventions.ExceptionHandling.Abstractions
{
    /// <summary>
    /// Defines a contract for writing standardized error responses when exceptions occur during request processing.
    /// </summary>
    internal interface IExceptionResponseWriter
    {
        /// <summary>
        /// Writes a standardized error response to the HTTP context based on the provided exception.
        /// </summary>
        /// <param name="httpContext">The HTTP context to write the response to.</param>
        /// <param name="exception">The exception that occurred during request processing.</param>
        /// <param name="cancellationToken">A cancellation token to observe while writing the response.</param>
        /// <returns>A task that represents the asynchronous write operation.</returns>
        /// <remarks>
        /// When the exception should not be handled (for example, because exception handling is disabled, its type is
        /// excluded, or it maps to an excluded status code), the original exception is re-thrown so that other
        /// middleware can handle it.
        /// </remarks>
        public ValueTask WriteResponseAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken);

        /// <summary>
        /// Writes a standardized error response to the HTTP context when the exception should be handled.
        /// </summary>
        /// <param name="httpContext">The HTTP context to write the response to.</param>
        /// <param name="exception">The exception that occurred during request processing.</param>
        /// <param name="cancellationToken">A cancellation token to observe while writing the response.</param>
        /// <returns><see langword="true"/> if a response was written; otherwise, <see langword="false"/>.</returns>
        public ValueTask<bool> TryWriteResponseAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken);
    }
}
