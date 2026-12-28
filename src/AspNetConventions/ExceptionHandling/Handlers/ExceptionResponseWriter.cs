using System;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.ExceptionHandling.Abstractions;
using AspNetConventions.Extensions;
using AspNetConventions.Http.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AspNetConventions.ExceptionHandling.Handlers
{
    /// <summary>
    /// Default implementation of <see cref="IExceptionResponseWriter"/> that writes standardized error responses based on the configured options and exception details.
    /// </summary>
    /// <param name="options">The AspNetConventions configuration options.</param>
    /// <param name="logger">The logger instance for logging exception details and response writing process.</param>
    internal sealed class ExceptionResponseWriter(
        IOptions<AspNetConventionOptions> options,
        ILogger<GlobalExceptionHandler> logger) : ConventionOptions(options), IExceptionResponseWriter
    {
        private readonly ILogger<GlobalExceptionHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        /// <summary>
        /// Gets the serializer options used instead of the configured adapter, or <see langword="null"/> to use the adapter.
        /// </summary>
        /// <remarks>
        /// Minimal API groups set this to the application-wide Minimal API JSON options, so error responses are
        /// serialized exactly like the successful responses of the same endpoints.
        /// </remarks>
        internal JsonSerializerOptions? SerializerOptions { get; init; }

        public async ValueTask WriteResponseAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            var handled = await TryWriteResponseAsync(httpContext, exception, cancellationToken)
                .ConfigureAwait(false);

            // Let the exception propagate to other middleware
            if (!handled)
            {
                ExceptionDispatchInfo.Capture(exception).Throw();
            }
        }

        public async ValueTask<bool> TryWriteResponseAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(httpContext);
            ArgumentNullException.ThrowIfNull(exception);

            var options = CreateOptionSnapshot();

            // If exception handling is not enabled, do not
            // write a response and let the exception propagate
            if (!options.ExceptionHandling.IsEnabled || httpContext.Response.HasStarted)
            {
                return false;
            }

            var exceptionHandlingFactory = new ExceptionHandlingFactory(httpContext, options, _logger);

            // Build the error response based on the exception and configured options
            var (response, statusCode) = await exceptionHandlingFactory
                .BuildResponseFromExceptionAsync(exception, null)
                .ConfigureAwait(false);

            // The exception is excluded or the hooks declined to handle it
            if (response == null)
            {
                return false;
            }

            // Discard headers set before the failure (for example a Location header)
            httpContext.Response.Clear();
            httpContext.PrepareErrorHeaders();

            // Set response details
            httpContext.Response.StatusCode = (int)statusCode;
            httpContext.Response.ContentType = ContentTypes.JsonUtf8;

            // Serialize and write the response
            if (SerializerOptions != null)
            {
                await JsonSerializer.SerializeAsync(
                    httpContext.Response.Body,
                    response,
                    response.GetType(),
                    SerializerOptions,
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await options.Json.GetSerializerAdapter().SerializeAsync(
                    httpContext.Response.Body,
                    response,
                    cancellationToken).ConfigureAwait(false);
            }

            return true;
        }
    }
}
