using System;
using System.Threading.Tasks;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AspNetConventions.ExceptionHandling.Filters
{
    /// <summary>
    /// Provides an ASP.NET Core Razor Pages filter that handles the unhandled exceptions of page handlers.
    /// </summary>
    /// <remarks>
    /// A request that accepts JSON, such as a <c>fetch</c> call to a page handler, gets the standardized JSON error
    /// response. Any other request, such as a browser loading the page, keeps the ASP.NET Core error handling: the
    /// developer exception page, or the error page set with <c>UseExceptionHandler</c>.
    /// </remarks>
    /// <param name="options">The options that configure exception handling behavior and response formatting.</param>
    /// <param name="logger">The logger used to record exception details and diagnostic information.</param>
    internal sealed class RazorPageExceptionFilter(
        IOptions<AspNetConventionOptions> options,
        ILogger<RazorPageExceptionFilter> logger) : ConventionOptions(options), IAsyncPageFilter
    {
        private readonly ILogger<RazorPageExceptionFilter> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        public async Task OnPageHandlerExecutionAsync(
            PageHandlerExecutingContext context,
            PageHandlerExecutionDelegate next)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(next);

            // The exception of the handler is returned in the context, not thrown
            var executedContext = await next().ConfigureAwait(false);
            var exception = executedContext.Exception;

            if (exception == null || executedContext.ExceptionHandled)
            {
                return;
            }

            CreateOptionSnapshot();
            var exceptionHandlingFactory = new ExceptionHandlingFactory(context.HttpContext, Options, _logger);

            if (!context.HttpContext.AcceptsJson())
            {
                // Observe the exception and let the ASP.NET Core error handling render the error page
                if (exceptionHandlingFactory.ShouldHandleException(exception))
                {
                    await Options.ExceptionHandling.Hooks.TryHandleAsync
                        .InvokeAsync(exception)
                        .ConfigureAwait(false);
                }

                return;
            }

            // The error response can no longer be written, let the original exception propagate
            if (context.HttpContext.Response.HasStarted)
            {
                return;
            }

            var (response, statusCode) = await exceptionHandlingFactory
                .BuildResponseFromExceptionAsync(exception, null)
                .ConfigureAwait(false);

            // Excluded or declined by a hook, let the exception propagate
            if (response == null)
            {
                return;
            }

            context.HttpContext.PrepareErrorHeaders();

            executedContext.Result = new ObjectResult(response)
            {
                StatusCode = (int)statusCode
            };

            executedContext.ExceptionHandled = true;
        }

        public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context)
            => Task.CompletedTask;
    }
}
