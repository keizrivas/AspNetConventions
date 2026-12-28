using System;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Threading.Tasks;
using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling.Abstractions;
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
            var mapper = GetExceptionMapper(exception);

            // Allow override exception mapper
            if (hooks.BeforeMappingAsync != null)
            {
                mapper = await hooks.BeforeMappingAsync(
                    mapper,
                    requestDescriptor
                ).ConfigureAwait(false);
            }

            // Map exception
            var exceptionDescriptor = MapException(mapper, exception);

            // Set original exception
            exceptionDescriptor.Exception = exception;

            // The built-in mapper has no access to the configured validation defaults
            var isBuiltInValidation = mapper is DefaultExceptionMapper
                && exception is ValidationException
                && exceptionDescriptor.StatusCode != null;

            if (isBuiltInValidation)
            {
                exceptionDescriptor.Type = options.Response.ErrorResponse.DefaultValidationType;
            }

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
                else if (mapper is MappedExceptionMapper
                    && exceptionDescriptor.StatusCode is HttpStatusCode mapped and >= HttpStatusCode.BadRequest)
                {
                    // Not used below 400, where it would describe a success ("OK"). Empty for non-standard status
                    // codes. Both use the default message.
                    var reasonPhrase = ReasonPhrases.GetReasonPhrase((int)mapped);
                    exceptionDescriptor.Message = reasonPhrase.Length > 0 ? reasonPhrase : null;
                }
                else if (isBuiltInValidation)
                {
                    exceptionDescriptor.Message = options.Response.ErrorResponse.DefaultValidationMessage;
                }
            }

            // Use default data if not set
            ApplyDefaults(exceptionDescriptor);

            // Allow override exception envelope
            if (hooks.AfterMappingAsync != null)
            {
                exceptionDescriptor = await hooks.AfterMappingAsync(
                    exceptionDescriptor,
                    mapper,
                    requestDescriptor
                ).ConfigureAwait(false);

                exceptionDescriptor = CompleteDescriptor(exceptionDescriptor, exception);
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
        /// Resolves the mapper of the exception. A mapper that fails must not hide the original exception, so the
        /// failure is logged and the built-in mapper is used.
        /// </summary>
        private IExceptionMapper GetExceptionMapper(Exception exception)
        {
            try
            {
                return _options.ExceptionHandling.GetExceptionMapper(exception, requestDescriptor);
            }
#pragma warning disable CA1031 // User code: the original exception is handled instead
            catch (Exception mapperException)
#pragma warning restore CA1031
            {
                _logger.LogException(
                    $"An exception mapper failed to check an exception of type {exception.GetType().Name}",
                    mapperException);

                return new DefaultExceptionMapper();
            }
        }

        /// <summary>
        /// Maps the exception. A mapper that fails must not hide the original exception, so the failure is logged
        /// and an empty descriptor is returned, which becomes the default error response.
        /// </summary>
        private ExceptionDescriptor MapException(IExceptionMapper mapper, Exception exception)
        {
            try
            {
                return ReplaceIfInvalid(mapper.MapException(exception, requestDescriptor), exception);
            }
#pragma warning disable CA1031 // User code: the original exception is handled instead
            catch (Exception mapperException)
#pragma warning restore CA1031
            {
                _logger.LogException(
                    $"{mapper.GetType().Name} failed to map an exception of type {exception.GetType().Name}",
                    mapperException);

                return new ExceptionDescriptor();
            }
        }

        /// <summary>
        /// Replaces a descriptor whose status code cannot be used for an exception response with an empty one, which
        /// becomes the default error response, as when a mapper fails.
        /// </summary>
        private ExceptionDescriptor ReplaceIfInvalid(ExceptionDescriptor exceptionDescriptor, Exception exception)
        {
            if (exceptionDescriptor.StatusCode is not HttpStatusCode statusCode
                || ExceptionStatusCode.GetRejectionReason(statusCode) is not string reason)
            {
                return exceptionDescriptor;
            }

            _logger.LogRejectedStatusCodeWarning(exception.GetType().Name, (int)statusCode, reason);
            return new ExceptionDescriptor();
        }

        /// <summary>
        /// Validates and completes a descriptor that was not created by a mapper, such as the one of a hook.
        /// </summary>
        private ExceptionDescriptor CompleteDescriptor(ExceptionDescriptor exceptionDescriptor, Exception exception)
        {
            exceptionDescriptor = ReplaceIfInvalid(exceptionDescriptor, exception);
            exceptionDescriptor.Exception ??= exception;
            ApplyDefaults(exceptionDescriptor);

            return exceptionDescriptor;
        }

        /// <summary>
        /// Completes the values that were not set with the configured defaults.
        /// </summary>
        private void ApplyDefaults(ExceptionDescriptor exceptionDescriptor)
        {
            var defaults = _options.Response.ErrorResponse;

            exceptionDescriptor.Type ??= defaults.DefaultErrorType;
            exceptionDescriptor.Message ??= defaults.DefaultErrorMessage;
            exceptionDescriptor.StatusCode ??= defaults.DefaultStatusCode;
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
            content = content is ExceptionDescriptor provided
                ? CompleteDescriptor(provided, exception)
                : await BuildExceptionDescriptorAsync(exception)
                    .ConfigureAwait(false);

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
