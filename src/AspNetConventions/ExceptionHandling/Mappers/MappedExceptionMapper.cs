using System;
using System.Net;
using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling.Abstractions;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Http.Services;

namespace AspNetConventions.ExceptionHandling.Mappers
{
    /// <summary>
    /// Maps an exception type registered with
    /// <see cref="ExceptionHandlingOptions.Map{TException}(HttpStatusCode, string?)"/>.
    /// </summary>
    /// <remarks>
    /// Instances are immutable, so cloned options can share them. A null type or message is completed by
    /// <see cref="ExceptionHandlingFactory"/>.
    /// </remarks>
    /// <param name="exceptionType">The mapped exception type. Derived types match too.</param>
    /// <param name="statusCode">The HTTP status code of the response.</param>
    /// <param name="type">The error type, or null to use the default error type.</param>
    /// <param name="message">Builds the response message, or null when no message was configured.</param>
    internal sealed class MappedExceptionMapper(
        Type exceptionType,
        HttpStatusCode statusCode,
        string? type,
        Func<Exception, string?>? message) : IExceptionMapper
    {
        public bool CanMapException(Exception exception, RequestDescriptor requestDescriptor)
        {
            return exceptionType.IsInstanceOfType(exception);
        }

        public ExceptionDescriptor MapException(Exception exception, RequestDescriptor requestDescriptor)
        {
            return new ExceptionDescriptor
            {
                StatusCode = statusCode,
                Type = type,
                Message = message?.Invoke(exception),
            };
        }
    }
}
