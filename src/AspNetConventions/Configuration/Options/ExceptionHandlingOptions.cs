using System;
using System.Collections.Generic;
using System.Net;
using System.Reflection;
using AspNetConventions.Core.Hooks;
using AspNetConventions.ExceptionHandling;
using AspNetConventions.ExceptionHandling.Abstractions;
using AspNetConventions.ExceptionHandling.Mappers;
using AspNetConventions.Http.Services;

namespace AspNetConventions.Configuration.Options
{
    /// <summary>
    /// Provides configuration options for exception handling.
    /// </summary>
    public sealed class ExceptionHandlingOptions : ICloneable
    {
        /// <summary>
        /// The mappings registered with <c>Map</c>, by exception type.
        /// </summary>
        private Dictionary<Type, MappedExceptionMapper> _mappings = [];

        /// <summary>
        /// Gets or sets whether exception handling is enabled.
        /// </summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>
        /// Gets the list of custom exception mappers.
        /// </summary>
        /// <remarks>
        /// Mappers are evaluated in insertion order and the first one whose
        /// <see cref="IExceptionMapper.CanMapException"/> returns <see langword="true"/> wins.
        /// They take precedence over the mappings registered with
        /// <see cref="Map{TException}(HttpStatusCode, string?)"/>.
        /// </remarks>
        public IList<IExceptionMapper> Mappers { get; private set; } = new List<IExceptionMapper>();

        /// <summary>
        /// Gets or sets the HTTP status codes that shouldn't be handled.
        /// </summary>
        public HashSet<HttpStatusCode> ExcludeStatusCodes { get; private set; } = [];

        /// <summary>
        /// Gets the exception types that shouldn't be handled.
        /// </summary>
        /// <remarks>
        /// Derived types are excluded too: adding <see cref="OperationCanceledException"/> also excludes
        /// <see cref="System.Threading.Tasks.TaskCanceledException"/>. Excluded exceptions propagate to the rest of
        /// the pipeline.
        /// </remarks>
        public HashSet<Type> ExcludeException { get; private set; } = [];

        /// <summary>
        /// Gets or sets the collection of hooks for customizing exception handling behavior.
        /// </summary>
        public ExceptionHandlingHooks Hooks { get; set; } = new();

        /// <summary>
        /// Maps <typeparamref name="TException"/>, and the exceptions derived from it, to an HTTP status code.
        /// </summary>
        /// <typeparam name="TException">The exception type to map.</typeparam>
        /// <param name="statusCode">The HTTP status code of the response. Codes from 400 to 599 are recommended.</param>
        /// <param name="type">
        /// The error type of the response. When omitted, <see cref="Response.ErrorResponseOptions.DefaultErrorType"/>
        /// is used.
        /// </param>
        /// <returns>The same <see cref="ExceptionHandlingOptions"/> instance, so calls can be chained.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="statusCode"/> is not between 200 and 599, or is 204, 205 or 304, which cannot
        /// carry an error body.
        /// </exception>
        /// <remarks>
        /// The most specific mapped type wins, regardless of the registration order. Mapping the same type again
        /// replaces the previous mapping. The response message is the exception message when exception details are
        /// included (see <see cref="Response.ErrorResponseOptions.IncludeExceptionDetails"/>), and the standard reason
        /// phrase of the status code otherwise.
        /// </remarks>
        public ExceptionHandlingOptions Map<TException>(HttpStatusCode statusCode, string? type = null)
            where TException : Exception
        {
            ExceptionStatusCode.ThrowIfInvalid(
                statusCode, $"Map<{typeof(TException).Name}>()", nameof(statusCode));

            _mappings[typeof(TException)] = new MappedExceptionMapper(typeof(TException), statusCode, type, null);
            return this;
        }

        /// <summary>
        /// Maps <typeparamref name="TException"/>, and the exceptions derived from it, to an HTTP status code and a
        /// response message.
        /// </summary>
        /// <typeparam name="TException">The exception type to map.</typeparam>
        /// <param name="statusCode">The HTTP status code of the response. Codes from 400 to 599 are recommended.</param>
        /// <param name="message">
        /// Builds the response message. Its result is sent in every environment, so it must not contain sensitive
        /// information. When it returns <see langword="null"/>, the message is chosen as if it was not provided.
        /// </param>
        /// <param name="type">
        /// The error type of the response. When omitted, <see cref="Response.ErrorResponseOptions.DefaultErrorType"/>
        /// is used.
        /// </param>
        /// <returns>The same <see cref="ExceptionHandlingOptions"/> instance, so calls can be chained.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="message"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="statusCode"/> is not between 200 and 599, or is 204, 205 or 304, which cannot
        /// carry an error body.
        /// </exception>
        /// <remarks>
        /// The most specific mapped type wins, regardless of the registration order. Mapping the same type again
        /// replaces the previous mapping.
        /// </remarks>
        public ExceptionHandlingOptions Map<TException>(
            HttpStatusCode statusCode, Func<TException, string?> message, string? type = null)
            where TException : Exception
        {
            ExceptionStatusCode.ThrowIfInvalid(
                statusCode, $"Map<{typeof(TException).Name}>()", nameof(statusCode));
            ArgumentNullException.ThrowIfNull(message);

            _mappings[typeof(TException)] = new MappedExceptionMapper(
                typeof(TException),
                statusCode,
                type,
                exception => message((TException)exception));
            return this;
        }

        /// <summary>
        /// Scans the specified assemblies for all concrete, non-generic implementations of
        /// <see cref="IExceptionMapper"/> that expose a public parameterless constructor,
        /// instantiates each one, and registers it in <see cref="Mappers"/>.
        /// </summary>
        /// <param name="assemblies">One or more assemblies to scan.</param>
        public void ScanAssemblies(params Assembly[] assemblies)
        {
            ArgumentNullException.ThrowIfNull(assemblies);
            Mappers = ExceptionMapperBuilder.ScanAssemblies(Mappers, assemblies);
        }

        /// <summary>
        /// Creates a deep clone of <see cref="ExceptionHandlingOptions"/> instance.
        /// </summary>
        /// <returns>A new <see cref="ExceptionHandlingOptions"/> instance with all nested objects cloned.</returns>
        public object Clone()
        {
            var cloned = (ExceptionHandlingOptions)MemberwiseClone();
            cloned._mappings = new Dictionary<Type, MappedExceptionMapper>(_mappings);
            cloned.Mappers = [.. Mappers];
            cloned.ExcludeException = [.. ExcludeException];
            cloned.ExcludeStatusCodes = [.. ExcludeStatusCodes];
            cloned.Hooks = (ExceptionHandlingHooks)Hooks.Clone();

            return cloned;
        }

        /// <summary>
        /// Gets the appropriate exception mapper for the given context.
        /// </summary>
        internal IExceptionMapper GetExceptionMapper(
            Exception exception,
            RequestDescriptor requestDescriptor)
        {

            // Try custom mappers first
            foreach (var mapper in Mappers)
            {
                if (mapper.CanMapException(exception, requestDescriptor))
                {
                    return mapper;
                }
            }

            // Then the mapped types, from the exception type up to its base types
            for (var type = exception.GetType(); type != null; type = type.BaseType)
            {
                if (_mappings.TryGetValue(type, out var mapping))
                {
                    return mapping;
                }
            }

            // Fall back to standard mapper
            return new DefaultExceptionMapper();
        }
    }
}
