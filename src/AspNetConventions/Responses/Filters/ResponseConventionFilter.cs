using System;
using System.Net;
using System.Threading.Tasks;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.ExceptionHandling.Abstractions;
using AspNetConventions.Extensions;
using AspNetConventions.Http.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Responses.Filters
{
    /// <summary>
    /// Wraps MVC and Razor Pages object results in the configured response envelope, and turns
    /// failures raised while the result is serialized into standardized error responses.
    /// </summary>
    internal sealed class ResponseConventionFilter(
        IOptions<AspNetConventionOptions> options,
        ILogger<ResponseConventionFilter> logger,
        IExceptionResponseWriter? exceptionResponseWriter = null) : ConventionOptions(options), IAsyncResultFilter
    {
        private readonly ILogger<ResponseConventionFilter> _logger = logger ?? NullLogger<ResponseConventionFilter>.Instance;

        public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(next);

            CreateOptionSnapshot();

            if (context.Result is ObjectResult objectResult)
            {
                if (Options.Response.IsEnabled)
                {
                    await WrapResponseAsync(context, objectResult).ConfigureAwait(false);
                }
                else
                {
                    UnwrapApiResult(objectResult, GetStatusCode(context, objectResult));
                }
            }

            // Serialized results can fail while being written, after the exception filters ran
            if (context.Result is ObjectResult or JsonResult)
            {
                await ExecuteSerializedResultAsync(context, next).ConfigureAwait(false);
                return;
            }

            await next().ConfigureAwait(false);
        }

        /// <summary>
        /// Wraps the payload of the object result in the configured response envelope.
        /// </summary>
        private async Task WrapResponseAsync(ResultExecutingContext context, ObjectResult objectResult)
        {
            var payload = objectResult.Value;

            // Create http request context and attach to HttpContext items
            var requestDescriptor = context.HttpContext.GetRequestDescriptor();

            var resultStatusCode = GetStatusCode(context, objectResult);
            requestDescriptor.SetStatusCode(resultStatusCode);

            var responseFactory = new ResponseFactory(Options, requestDescriptor, _logger);

            // Check if the response is already wrapped
            if (responseFactory.IsWrappedResponse(payload))
            {
                return;
            }

            // Build the wrapped response
            var (response, statusCode) = await responseFactory.BuildResponseAsync(payload)
                .ConfigureAwait(false);

            // Wrapping declined by a hook, or nothing to wrap: keep the original result
            if (response == null)
            {
                UnwrapApiResult(objectResult, resultStatusCode);
                return;
            }

            context.Result = new ObjectResult(response)
            {
                StatusCode = (int)statusCode
            };

            objectResult.Value = response;
            objectResult.StatusCode = (int)statusCode;
        }

        /// <summary>
        /// Gets the status code of the response.
        /// </summary>
        private static HttpStatusCode GetStatusCode(ResultExecutingContext context, ObjectResult objectResult)
        {
            var statusCode = (HttpStatusCode)(objectResult.StatusCode
                ?? context.HttpContext.Response.StatusCode);

            // MVC does not know the status code of an action declared as ApiResult or ActionResult<ApiResult>,
            // and uses the default one
            return statusCode == HttpStatusCode.OK && objectResult.Value is ApiResult apiResult
                ? apiResult.StatusCode
                : statusCode;
        }

        /// <summary>
        /// Replaces an <see cref="ApiResult"/> by its value, for responses that are not wrapped.
        /// </summary>
        /// <remarks>The serializers would write the <see cref="ApiResult"/> itself, which does not include its value.</remarks>
        private static void UnwrapApiResult(ObjectResult objectResult, HttpStatusCode statusCode)
        {
            if (objectResult.Value is ApiResult apiResult)
            {
                objectResult.Value = apiResult.GetValue();
                objectResult.StatusCode = (int)statusCode;
                objectResult.DeclaredType = null;
            }
        }

        /// <summary>
        /// Executes a serialized result, and writes a standardized error response if serialization
        /// fails before the response has started.
        /// </summary>
        private async Task ExecuteSerializedResultAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            ResultExecutedContext executedContext;

            try
            {
                executedContext = await next().ConfigureAwait(false);
            }
            catch (Exception exception) when (CanWriteErrorResponse(context.HttpContext))
            {
                if (!await TryWriteErrorResponseAsync(context.HttpContext, exception).ConfigureAwait(false))
                {
                    throw;
                }

                return;
            }

            if (executedContext.Exception != null
                && !executedContext.ExceptionHandled
                && CanWriteErrorResponse(context.HttpContext)
                && await TryWriteErrorResponseAsync(context.HttpContext, executedContext.Exception).ConfigureAwait(false))
            {
                executedContext.ExceptionHandled = true;
            }
        }

        private bool CanWriteErrorResponse(HttpContext httpContext)
        {
            return exceptionResponseWriter != null
                && Options.ExceptionHandling.IsEnabled
                && !httpContext.Response.HasStarted;
        }

        private async Task<bool> TryWriteErrorResponseAsync(HttpContext httpContext, Exception exception)
        {
            // Discard the partially formatted result
            httpContext.Response.Clear();

            try
            {
                return await exceptionResponseWriter!
                    .TryWriteResponseAsync(httpContext, exception, httpContext.RequestAborted)
                    .ConfigureAwait(false);
            }
#pragma warning disable CA1031 // The original exception is re-thrown by the caller
            catch (Exception writeException)
#pragma warning restore CA1031
            {
                _logger.LogException("Failed to write the error response for a result serialization failure", writeException);
                return false;
            }
        }
    }
}
