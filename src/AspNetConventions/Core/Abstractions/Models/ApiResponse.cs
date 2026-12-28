using System.Net;
using AspNetConventions.Core.Enums;
using AspNetConventions.Http.Models;

namespace AspNetConventions.Core.Abstractions.Models
{
    /// <summary>
    /// Represents a standardized API response with common properties.
    /// </summary>
    /// <remarks>
    /// This abstract base class provides the foundation for all standardized API responses in AspNetConventions,
    /// ensuring consistent response structure across different endpoint types.
    /// </remarks>
    public abstract class ApiResponse
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ApiResponse"/> class with the specified HTTP status code.
        /// </summary>
        /// <param name="statusCode">The HTTP status code for the response.</param>
        /// <remarks>
        /// The constructor automatically sets the <see cref="Status"/> property based on the status code.
        /// </remarks>
        protected ApiResponse(HttpStatusCode statusCode)
            : this(statusCode, (int)statusCode <= 399 ? ResponseStatus.Success : ResponseStatus.Failure)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ApiResponse"/> class with the specified HTTP status code and
        /// response status.
        /// </summary>
        /// <param name="statusCode">The HTTP status code for the response.</param>
        /// <param name="status">The response status, whatever the status code.</param>
        protected ApiResponse(HttpStatusCode statusCode, ResponseStatus status)
        {
            StatusCode = (int)statusCode;
            Status = status;
        }

        /// <summary>
        /// Gets or sets the response status.
        /// </summary>
        public ResponseStatus Status { get; }

        /// <summary>
        /// Gets or sets the HTTP status code.
        /// </summary>
        public int StatusCode { get; } = (int)HttpStatusCode.OK;

        /// <summary>
        /// Gets or sets an optional message.
        /// </summary>
        public string? Message { get; set; }

        /// <summary>
        /// Gets or sets response metadata.
        /// </summary>
        public Metadata? Metadata { get; set; }

    }
}
