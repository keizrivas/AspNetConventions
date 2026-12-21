using System;
using System.Collections.Generic;
using System.Net;
using System.Reflection;
using AspNetConventions.Core.Hooks;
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
        /// Gets or sets whether exception handling is enabled.
        /// </summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>
        /// Gets the list of custom exception mappers.
        /// </summary>
        /// <remarks>
        /// Mappers are evaluated in insertion order and the first one whose
        /// <see cref="IExceptionMapper.CanMapException"/> returns <see langword="true"/> wins.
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

            // Fall back to standard mapper
            return new DefaultExceptionMapper();
        }
    }
}
