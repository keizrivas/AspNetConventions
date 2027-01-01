using System;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Extensions;
using AspNetConventions.Http.Models;
using AspNetConventions.Http.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;

namespace AspNetConventions.Responses.ContentConverter
{
    /// <summary>
    /// Converts collection results to standardized API responses with pagination metadata.
    /// </summary>
    /// <remarks>
    /// This converter handles <see cref="ICollectionResult"/> implementations and supports
    /// custom adapters for converting external collection types into the standard format.
    /// </remarks>
    internal class CollectionResultConverter(AspNetConventionOptions options) : IApiResultConverter
    {
        private readonly AspNetConventionOptions _options = options ?? throw new ArgumentNullException(nameof(options));

        private ICollectionResult? _collectionResult;

        public bool CanConvert(object content)
        {
            _collectionResult = TryResolve(content);
            return _collectionResult != null;
        }

        public ApiResult Convert(object content, RequestDescriptor requestDescriptor)
        {
            var paginationMetadata = GetPaginationMetadata(_collectionResult!, requestDescriptor);

            return new ApiResult<object>(
                value: _collectionResult!.Items,
                statusCode: requestDescriptor.StatusCode)
                .WithPagination(paginationMetadata);
        }

        /// <summary>
        /// Attempts to resolve the provided data into an <see cref="ICollectionResult"/> using registered adapters.
        /// </summary>
        /// <param name="data">The data to resolve.</param>
        /// <returns>The resolved <see cref="ICollectionResult"/> if successful; otherwise, null.</returns>
        private ICollectionResult? TryResolve(object data)
        {
            // Already our standard type
            if (data is ICollectionResult collection)
            {
                return collection;
            }

            // Try adapters
            foreach (var adapter in _options.Response.CollectionResultAdapters)
            {
                if (adapter.CanHandle(data))
                {
                    return adapter.Convert(data);
                }
            }

            return null;
        }

        /// <summary>
        /// Generates pagination metadata for the response based on the provided response collection.
        /// </summary>
        /// <param name="collectionResult">The collection result containing pagination information.</param>
        /// <param name="requestDescriptor">The request descriptor providing context for the current request.</param>
        /// <returns>A <see cref="PaginationMetadata"/> object containing pagination details, or null if pagination metadata inclusion is disabled.</returns>
        private PaginationMetadata? GetPaginationMetadata(ICollectionResult collectionResult, RequestDescriptor requestDescriptor)
        {
            if (!_options.Response.Pagination.IncludeMetadata)
            {
                return null;
            }

            // Get pagination parameters names
            var pageSizeName = _options.Response.Pagination.PageSizeParameterName;
            var pageNumberName = _options.Response.Pagination.PageNumberParameterName;

            // Keys the endpoint binds, so the metadata and the links match the page it returned
            var httpContext = requestDescriptor.HttpContext;
            var pageSizeKey = EndpointQueryNames.Find(httpContext, pageSizeName);
            var pageNumberKey = EndpointQueryNames.Find(httpContext, pageNumberName);

            // Determine page size
            var pageSize = collectionResult.PageSize
                ?? GetQueryNumber(requestDescriptor, pageSizeKey, pageSizeName)
                ?? _options.Response.Pagination.DefaultPageSize;

            // Determine page number
            var pageNumber = collectionResult.PageNumber
                ?? GetQueryNumber(requestDescriptor, pageNumberKey, pageNumberName)
                ?? 1;

            // Create pagination metadata
            var paginationMetadata = new PaginationMetadata(
                collectionResult.TotalRecords,
                pageNumber,
                pageSize
            );

            // Build pagination links
            if (_options.Response.Pagination.IncludeLinks)
            {
                var caseConverter = _options.Route.GetCaseConverter();
                paginationMetadata.BuildLinks(
                    httpContext,
                    pageSizeKey ?? caseConverter.Convert(pageSizeName),
                    pageNumberKey ?? caseConverter.Convert(pageNumberName)
                );
            }

            // Set navigation flags
            if (_options.Response.Pagination.IncludeNavigationFlags)
            {
                paginationMetadata.HasNextPage = paginationMetadata.PageNumber < paginationMetadata.TotalPages;
                paginationMetadata.HasPreviousPage = paginationMetadata.PageNumber > 1;
            }

            return paginationMetadata;
        }

        /// <summary>
        /// Reads a positive number from the query string, using only the keys that the endpoint binds.
        /// </summary>
        /// <param name="requestDescriptor">The request descriptor providing context for the current request.</param>
        /// <param name="boundKey">The key bound by the endpoint, or null if it does not declare the parameter.</param>
        /// <param name="parameterName">The configured parameter name, matched loosely when there is no bound key.</param>
        private int? GetQueryNumber(RequestDescriptor requestDescriptor, string? boundKey, string parameterName)
        {
            if (boundKey == null)
            {
                return requestDescriptor.HttpContext.GetNumericParameter(parameterName);
            }

            var query = requestDescriptor.HttpContext.Request.Query;

            // MVC looks up the converted name first, see QueryValueProvider
            if (requestDescriptor.HttpContext.GetEndpoint()?.Metadata.GetMetadata<ActionDescriptor>() != null
                && query.TryGetValue(_options.Route.GetCaseConverter().Convert(boundKey), out var converted))
            {
                return ParsePositive(converted);
            }

            return query.TryGetValue(boundKey, out var value) ? ParsePositive(value) : null;
        }

        private static int? ParsePositive(string? value)
        {
            return int.TryParse(value, out var number) && number > 0 ? number : null;
        }
    }
}
