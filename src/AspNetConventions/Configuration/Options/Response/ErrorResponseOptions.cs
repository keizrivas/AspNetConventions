using System;
using System.Collections.Generic;
using System.Net;
using AspNetConventions.ExceptionHandling;

namespace AspNetConventions.Configuration.Options.Response
{
    public sealed class ErrorResponseOptions : ICloneable
    {
        private HttpStatusCode _defaultStatusCode = HttpStatusCode.InternalServerError;

        /// <summary>
        /// Gets or sets the default HTTP status code for unhandled exceptions.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when the value is not between 200 and 599, or is 204, 205 or 304, which cannot carry an error body.
        /// </exception>
        public HttpStatusCode DefaultStatusCode
        {
            get => _defaultStatusCode;
            set
            {
                ExceptionStatusCode.ThrowIfInvalid(value, nameof(DefaultStatusCode), nameof(value));
                _defaultStatusCode = value;
            }
        }

        /// <summary>
        /// Gets or sets the default type for unhandled exceptions.
        /// </summary>
        public string DefaultErrorType { get; set; } = "UNEXPECTED_ERROR";

        /// <summary>
        /// Gets or sets the default response message for unhandled exceptions.
        /// </summary>
        public string DefaultErrorMessage { get; set; } = "An unexpected error occurred.";

        /// <summary>
        /// Gets or sets the default type for validation exceptions.
        /// </summary>
        public string DefaultValidationType { get; set; } = "VALIDATION_ERROR";

        /// <summary>
        /// Gets or sets the default response message for validation exceptions.
        /// </summary>
        public string DefaultValidationMessage { get; set; } = "One or more validation errors occurred.";

        /// <summary>
        /// Gets the collection of allowed ProblemDetails extension keys that can be included in error responses.
        /// </summary>
        public HashSet<string> AllowedProblemDetailsExtensions { get; private set; } = new(StringComparer.Ordinal);

        /// <summary>
        /// Gets or sets a value indicating whether the exception details should be included in the response output.
        /// </summary>
        /// <value>
        /// When true, exception details are included in error responses (Not recommended for production). 
        /// When false, exception details will be omitted from the response. 
        /// Default is null, which means exception details are included in development environments and omitted in production.</value>
        public bool? IncludeExceptionDetails { get; set; }

        /// <summary>
        /// Maximum depth for nested stack trace
        /// </summary>
        public int MaxStackTraceDepth { get; set; } = 10;

        /// <summary>
        /// Creates a deep clone of <see cref="ErrorResponseOptions"/> instance.
        /// </summary>
        /// <returns>A new <see cref="ErrorResponseOptions"/> instance with all nested objects cloned.</returns>
        public object Clone()
        {
            var cloned = (ErrorResponseOptions)MemberwiseClone();
            cloned.AllowedProblemDetailsExtensions = new HashSet<string>(
                AllowedProblemDetailsExtensions,
                StringComparer.Ordinal
            );

            return cloned;
        }
    }
}
