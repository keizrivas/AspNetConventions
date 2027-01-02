using System;
using System.Net;
using System.Threading.Tasks;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Extensions;
using AspNetConventions.Http.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AspNetConventions.Responses.Filters
{
    /// <summary>
    /// An endpoint filter that applies AspNetConventions response formatting to Minimal API endpoints.
    /// </summary>
    /// <param name="options">The convention options for response formatting.</param>
    /// <remarks>
    /// This filter intercepts endpoint execution results and applies standardized response formatting
    /// according to the configured AspNetConventions options.
    /// </remarks>
    public sealed class ResponseConventionEndpointFilter(AspNetConventionOptions options) : IEndpointFilter
    {
        /// <summary>
        /// Asynchronously invokes the endpoint filter to apply response conventions.
        /// </summary>
        /// <param name="context">The endpoint filter invocation context containing HTTP context and arguments.</param>
        /// <param name="next">The delegate to invoke the next filter in the chain or the endpoint itself.</param>
        /// <returns>The filtered result, typically a JSON response with standardized formatting.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="context"/> or <paramref name="next"/> is null.</exception>
        public async ValueTask<object?> InvokeAsync(
            EndpointFilterInvocationContext context,
            EndpointFilterDelegate next)
        {
            ArgumentNullException.ThrowIfNull(next, nameof(next));
            ArgumentNullException.ThrowIfNull(context, nameof(context));

            var result = await next(context).ConfigureAwait(false);
            if (context.HttpContext.Response.HasStarted)
            {
                return result;
            }

            if (!options.Response.IsEnabled)
            {
                return UnwrapApiResult(context.HttpContext, result);
            }

            object? content;
            HttpStatusCode statusCode;

            switch (result)
            {
                // ApiResult is not an IResult, so ASP.NET Core would serialize it as-is
                // and lose its value. Wrap it like any other result.
                case ApiResult apiResultValue:
                    content = apiResultValue;
                    statusCode = apiResultValue.StatusCode;
                    break;

                case IResult iResult when !IsTerminalResult(iResult):
                    // Unwrap nested results
                    if (iResult is INestedHttpResult nestedResult)
                    {
                        iResult = nestedResult.Result;
                    }

                    if (IsTerminalResult(iResult))
                    {
                        return result;
                    }

                    // The original result is replaced by a JSON envelope and never executes,
                    // so carry over the Location header it would have written.
                    CopyLocationHeader(context.HttpContext, iResult);

                    content = (iResult as IValueHttpResult)?.Value;
                    statusCode = (HttpStatusCode)(
                        iResult is IStatusCodeHttpResult { StatusCode: int status } ? status
                        : result is IStatusCodeHttpResult { StatusCode: int outerStatus } ? outerStatus
                        : content is ApiResult contentResult ? (int)contentResult.StatusCode
                        : context.HttpContext.Response.StatusCode);
                    break;

                default:
                    return result;
            }

            // Set status code from result
            var requestDescriptor = context.HttpContext.GetRequestDescriptor();
            requestDescriptor.SetStatusCode(statusCode);

            var logger = context.HttpContext.RequestServices.GetService<ILogger<ResponseFactory>>();
            var responseFactory = new ResponseFactory(options, requestDescriptor, logger);
            var apiResult = responseFactory.GetRequestResultFromContent(content);

            // Already wrapped
            if (responseFactory.IsWrappedResponse(apiResult))
            {
                return UnwrapApiResult(context.HttpContext, result);
            }

            var (response, responseStatusCode) = await responseFactory
                .BuildResponseAsync(apiResult)
                .ConfigureAwait(false);

            // Wrapping declined by a hook
            if (response == null)
            {
                return UnwrapApiResult(context.HttpContext, result);
            }

            return Results.Json(response, statusCode: (int)responseStatusCode);
        }

        /// <summary>
        /// Replaces an <see cref="ApiResult"/> by its value and status code, and returns any other result as it is.
        /// </summary>
        /// <param name="httpContext">The current HTTP context.</param>
        /// <param name="result">The endpoint result.</param>
        /// <returns>The result to execute when responses are not wrapped.</returns>
        /// <remarks>ASP.NET Core would serialize the <see cref="ApiResult"/> itself, which does not include its value.</remarks>
        private static object? UnwrapApiResult(HttpContext httpContext, object? result)
        {
            if (result is ApiResult apiResult)
            {
                return Results.Json(apiResult.GetValue(), statusCode: (int)apiResult.StatusCode);
            }

            var httpResult = result is INestedHttpResult nestedResult ? nestedResult.Result : result as IResult;
            if (httpResult is not IValueHttpResult { Value: ApiResult value })
            {
                return result;
            }

            // The original result never executes, so carry over what it would have written
            CopyLocationHeader(httpContext, httpResult);

            var statusCode = (httpResult as IStatusCodeHttpResult)?.StatusCode ?? (int)value.StatusCode;
            return Results.Json(value.GetValue(), statusCode: statusCode);
        }

        /// <summary>
        /// Writes the <c>Location</c> header of <c>Created</c>, <c>Accepted</c>, <c>CreatedAtRoute</c> and
        /// <c>AcceptedAtRoute</c> results (including their generic variants), as those results would when executed.
        /// </summary>
        /// <param name="httpContext">The current HTTP context.</param>
        /// <param name="result">The endpoint result.</param>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a route-based result does not match any route, like ASP.NET Core does.
        /// </exception>
        private static void CopyLocationHeader(HttpContext httpContext, IResult result)
        {
            var location = result switch
            {
                Created created => created.Location,
                Accepted accepted => accepted.Location,
                CreatedAtRoute createdAtRoute => GetRouteLocation(httpContext, createdAtRoute.RouteName, createdAtRoute.RouteValues),
                AcceptedAtRoute acceptedAtRoute => GetRouteLocation(httpContext, acceptedAtRoute.RouteName, acceptedAtRoute.RouteValues),
                _ => GetGenericResultLocation(httpContext, result),
            };

            if (!string.IsNullOrEmpty(location))
            {
                httpContext.Response.Headers.Location = location;
            }
        }

        private static string? GetGenericResultLocation(HttpContext httpContext, IResult result)
        {
            var type = result.GetType();
            if (!type.IsGenericType)
            {
                return null;
            }

            var definition = type.GetGenericTypeDefinition();
            if (definition == typeof(Created<>) || definition == typeof(Accepted<>))
            {
                return type.GetProperty(nameof(Created.Location))?.GetValue(result) as string;
            }

            if (definition == typeof(CreatedAtRoute<>) || definition == typeof(AcceptedAtRoute<>))
            {
                return GetRouteLocation(
                    httpContext,
                    type.GetProperty(nameof(CreatedAtRoute.RouteName))?.GetValue(result) as string,
                    type.GetProperty(nameof(CreatedAtRoute.RouteValues))?.GetValue(result) as RouteValueDictionary);
            }

            return null;
        }

        private static string GetRouteLocation(HttpContext httpContext, string? routeName, RouteValueDictionary? routeValues)
        {
            var linkGenerator = httpContext.RequestServices.GetRequiredService<LinkGenerator>();
            return linkGenerator.GetUriByRouteValues(httpContext, routeName, routeValues, fragment: FragmentString.Empty)
                ?? throw new InvalidOperationException("No route matches the supplied values.");
        }

        /// <summary>
        /// Determines if the specified result is a terminal result that should not be wrapped.
        /// </summary>
        /// <param name="result">The result to check.</param>
        /// <returns>true if the result is terminal; otherwise, false.</returns>
        private static bool IsTerminalResult(IResult result)
        {
            return result is
                IFileHttpResult or
                RedirectHttpResult or
                ChallengeHttpResult or
                ForbidHttpResult or
                SignInHttpResult or
                SignOutHttpResult;
        }
    }
}
