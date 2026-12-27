using System;
using System.Net;
using System.Threading.Tasks;
using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling.Mappers;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Extensions;
using AspNetConventions.Http.Services;
using AspNetConventions.Responses;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AspNetConventions.ExceptionHandling
{
    /// <summary>
    /// Provides helper methods for exception handling in AspNetConventions.
    /// </summary>
    /// <param name="requestDescriptor">The descriptor of the current request, containing metadata for exception handling.</param>
    /// <param name="options">The AspNetConventions configuration options for exception handling.</param>
    /// <param name="logger">Optional logger for diagnostic information during exception handling.</param>
    /// <remarks>
    /// This class handles the complete exception processing pipeline, including exception mapping,
    /// logging, and response building.
    /// </remarks>
    internal sealed class ExceptionHandlingFactory(RequestDescriptor requestDescriptor, AspNetConventionOptions options, ILogger? logger = null)
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ExceptionHandlingFactory"/> class using an HttpContext.
        /// </summary>
        /// <param name="httpContext">The current HTTP context.</param>
        /// <param name="options">The AspNetConventions configuration options.</param>
        /// <param name="logger">Optional logger for diagnostic information.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="httpContext"/> or <paramref name="options"/> is null.</exception>
        public ExceptionHandlingFactory(HttpContext httpContext, AspNetConventionOptions options, ILogger? logger = null)
            : this(httpContext.GetRequestDescriptor(), options, logger)
        {
        }

        private readonly ILogger _logger = logger ?? NullLogger<ExceptionHandlingFactory>.Instance;

        private readonly AspNetConventionOptions _options = options ?? throw new ArgumentNullException(nameof(options));

        /// <summary>
        /// Builds an exception descriptor from request context and exception.
        /// </summary>
        /// <param name="exception">The exception to process.</param>
        /// <returns>An <see cref="ExceptionDescriptor"/> if the exception should be handled; otherwise, null (declined by a hook or mapped to an excluded status code).</returns>
        /// <exception cref="InvalidOperationException">Thrown when critical services are missing or configuration is invalid.</exception>
        internal async Task<ExceptionDescriptor?> BuildExceptionDescriptorAsync(Exception exception)
        {
            var hooks = _options.ExceptionHandling.Hooks;

            var shouldHandle = await hooks.ShouldHandleAsync.InvokeAsync<bool?>(
                exception,
                requestDescriptor)
                .ConfigureAwait(false) ?? true;

            // Check if we should handle this exception
            if (!shouldHandle)
            {
                return null;
            }

            // Get mapper
            var mapper = _options.ExceptionHandling.GetExceptionMapper(
                exception,
                requestDescriptor);

            // Allow override exception mapper
            if (hooks.BeforeMappingAsync != null)
            {
                mapper = await hooks.BeforeMappingAsync(
                    mapper,
                    requestDescriptor
                ).ConfigureAwait(false);
            }

            // Map exception
            var exceptionDescriptor = mapper.MapException(
                exception,
                requestDescriptor);

            // Set original exception
            exceptionDescriptor.Exception = exception;

            // Built-in mappers, and mapped types without a message, only set the status code and type.
            // Expose the exception message under the same rule that governs exception details, so it is
            // not disclosed by default outside development.
            if (exceptionDescriptor.Message == null
                && mapper is (DefaultExceptionMapper or MappedExceptionMapper))
            {
                if (options.Response.ErrorResponse.IncludeExceptionDetails ?? requestDescriptor.IsDevelopment)
                {
                    exceptionDescriptor.Message = exception.Message;
                }
                else if (mapper is MappedExceptionMapper && exceptionDescriptor.StatusCode is HttpStatusCode mapped)
                {
                    // Empty for non-standard status codes, which use the default message
                    var reasonPhrase = ReasonPhrases.GetReasonPhrase((int)mapped);
                    exceptionDescriptor.Message = reasonPhrase.Length > 0 ? reasonPhrase : null;
                }
            }

            // Use default data if not set
            exceptionDescriptor.Type ??= options.Response.ErrorResponse.DefaultErrorType;
            exceptionDescriptor.Message ??= options.Response.ErrorResponse.DefaultErrorMessage;
            exceptionDescriptor.StatusCode ??= options.Response.ErrorResponse.DefaultStatusCode;

            // Allow override exception envelope
            if (hooks.AfterMappingAsync != null)
            {
                exceptionDescriptor = await hooks.AfterMappingAsync(
                    exceptionDescriptor,
                    mapper,
                    requestDescriptor
                ).ConfigureAwait(false);
            }

            // Mapped to an excluded status code, let the exception propagate
            if (exceptionDescriptor.StatusCode is HttpStatusCode mappedStatusCode
                && _options.ExceptionHandling.ExcludeStatusCodes.Contains(mappedStatusCode))
            {
                return null;
            }

            // Log exception if needed
            if (exceptionDescriptor.ShouldLog)
            {
                _logger.LogExceptionDescriptor(
                    exceptionDescriptor.LogLevel,
                    exceptionDescriptor.StatusCode,
                    exceptionDescriptor.Type,
                    exceptionDescriptor.Message,
                    exception);
            }

            return exceptionDescriptor;
        }

        /// <summary>
        /// Determines if the specified exception should be handled by the exception handling system.
        /// </summary>
        /// <param name="exception">The exception to evaluate.</param>
        /// <returns>true if the exception should be handled; otherwise, false.</returns>
        /// <remarks>
        /// <para>
        /// An exception is not handled when its type, or one of its base types, is listed in
        /// <see cref="ExceptionHandlingOptions.ExcludeException"/>, or when it is an
        /// <see cref="OperationCanceledException"/> caused by the client disconnecting: there is nobody left to
        /// read the response, and ASP.NET Core treats the request as aborted.
        /// </para>
        /// <para>
        /// <see cref="ExceptionHandlingOptions.ExcludeStatusCodes"/> is checked after mapping, against the status
        /// code the mapper returns, in <see cref="BuildExceptionDescriptorAsync"/>.
        /// </para>
        /// </remarks>
        internal bool ShouldHandleException(Exception exception)
        {
            if (!_options.ExceptionHandling.IsEnabled)
            {
                return false;
            }

            if (exception is OperationCanceledException
                && requestDescriptor.HttpContext.RequestAborted.IsCancellationRequested)
            {
                return false;
            }

            return !IsExcludedException(exception.GetType());
        }

        /// <summary>
        /// Determines whether the exception type, or one of its base types, is listed in
        /// <see cref="ExceptionHandlingOptions.ExcludeException"/>.
        /// </summary>
        private bool IsExcludedException(Type exceptionType)
        {
            var excluded = _options.ExceptionHandling.ExcludeException;
            if (excluded.Count == 0)
            {
                return false;
            }

            for (var type = exceptionType; type != null; type = type.BaseType)
            {
                if (excluded.Contains(type))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Builds a response from an exception, applying exception handling conventions.
        /// </summary>
        /// <param name="exception">The exception to handle.</param>
        /// <param name="content">Optional existing content that may be wrapped.</param>
        /// <returns>A tuple containing the response object and HTTP status code.</returns>
        /// <exception cref="InvalidOperationException">Thrown when response building fails due to configuration issues.</exception>
        internal async Task<(object? Response, HttpStatusCode StatusCode)> BuildResponseFromExceptionAsync(
            Exception exception, object? content)
        {
            // Check if should handle the exception
            if (!ShouldHandleException(exception))
            {
                return (null, requestDescriptor.StatusCode);
            }

            // Invoke global handle hook
            await options.ExceptionHandling.Hooks.TryHandleAsync
                .InvokeAsync(exception)
                .ConfigureAwait(false);

            var responseFactory = new ResponseFactory(options, requestDescriptor, _logger);

            // Check if response is already wrapped
            if (responseFactory.IsWrappedResponse(content))
            {
                return (null, requestDescriptor.StatusCode);
            }

            // Build exception descriptor
            if (content is not ExceptionDescriptor)
            {
                content = await BuildExceptionDescriptorAsync(exception)
                    .ConfigureAwait(false);
            }

            // Declined by a hook or mapped to an excluded status code
            if (content == null)
            {
                return (null, requestDescriptor.StatusCode);
            }

            // Build the exception response
            return await responseFactory.BuildResponseAsync(content)
                .ConfigureAwait(false);
        }
    }
}
