using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Threading.Tasks;
using AspNetConventions.ExceptionHandling.Abstractions;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Http.Services;
using Microsoft.AspNetCore.Http;

namespace AspNetConventions.ExceptionHandling.Mappers
{
    /// <summary>
    /// Standard exception mapper for the .NET exceptions whose meaning does not depend on the application.
    /// </summary>
    /// <remarks>
    /// Exceptions such as <see cref="KeyNotFoundException"/> or <see cref="ArgumentException"/> are not mapped to a
    /// client error, because they usually reveal a server bug. They fall back to the default error response unless
    /// the application maps them.
    /// </remarks>
    internal sealed class DefaultExceptionMapper : IExceptionMapper
    {
        private static readonly Dictionary<Type, (HttpStatusCode StatusCode, string ErrorType)> _exceptionMappings = new()
        {
            [typeof(ValidationException)] = (HttpStatusCode.BadRequest, "VALIDATION_ERROR"),
            [typeof(NotImplementedException)] = (HttpStatusCode.NotImplemented, "NOT_IMPLEMENTED"),
            // A server-side operation timed out or was cancelled. 408 (Request Timeout) is reserved for a client
            // that is too slow to send its request, and browsers resend requests that receive it.
            // Cancellations caused by the client disconnecting are not handled (see ExceptionHandlingFactory).
            [typeof(TimeoutException)] = (HttpStatusCode.GatewayTimeout, "TIMEOUT"),
            [typeof(TaskCanceledException)] = (HttpStatusCode.ServiceUnavailable, "REQUEST_CANCELLED"),
            [typeof(OperationCanceledException)] = (HttpStatusCode.ServiceUnavailable, "OPERATION_CANCELLED"),
        };

        public bool CanMapException(Exception exception, RequestDescriptor requestDescriptor)
        {
            return GetMapping(exception).StatusCode != null;
        }

        public ExceptionDescriptor MapException(Exception exception, RequestDescriptor requestDescriptor)
        {
            var (statusCode, errorCode) = GetMapping(exception);

            var result = new ExceptionDescriptor
            {
                StatusCode = statusCode,
                Type = errorCode,
            };

            // Only for the mapped type: the errors contain the exception message, which must not be
            // disclosed for exceptions that fall back to the default error response
            if (statusCode != null && TryGetValidationErrors(exception, out var validationErrors))
            {
                result.Value = validationErrors;
            }

            return result;
        }

        /// <summary>
        /// Retrieves the HTTP status code and error code mapping for the specified exception type
        /// </summary>
        /// <returns>A tuple containing the mapped HTTP status code and error code.</returns>
        private static (HttpStatusCode? StatusCode, string? ErrorCode) GetMapping(Exception exception)
        {
            // ASP.NET Core throws it for invalid requests (for example a malformed body, or 413 when it is too
            // large), and it carries the status code of the response
            if (exception is BadHttpRequestException { StatusCode: >= 400 and <= 599 } badRequest)
            {
                return ((HttpStatusCode)badRequest.StatusCode, "CLIENT_ERROR");
            }

            return _exceptionMappings.TryGetValue(exception.GetType(), out var mapping)
                ? mapping
                : (null, null);
        }

        /// <summary>
        /// Attempts to extract validation errors from the specified exception if it represents a validation failure.
        /// </summary>
        /// <param name="exception">The exception to inspect for validation errors.</param>
        /// <param name="errors">The lists of validation error messages.</param>
        /// <returns>true if validation errors were successfully extracted from the exception; otherwise, false.</returns>
        private static bool TryGetValidationErrors(
            Exception exception,
            out Dictionary<string, HashSet<string>>? errors)
        {
            errors = null;

            // Support built-in ValidationException
            if (exception is ValidationException validationEx &&
                validationEx.ValidationResult is { ErrorMessage: not null })
            {
                errors = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
                var message = validationEx.ValidationResult.ErrorMessage;

                foreach (var memberName in validationEx.ValidationResult.MemberNames)
                {
                    if (!errors.TryGetValue(memberName, out var messages))
                    {
                        messages = new HashSet<string>(StringComparer.Ordinal);
                        errors.Add(memberName, messages);
                    }

                    messages.Add(message);
                }

                return errors.Count > 0;
            }

            return false;
        }
    }
}
