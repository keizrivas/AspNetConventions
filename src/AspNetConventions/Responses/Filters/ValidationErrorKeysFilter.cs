using System;
using System.Collections.Generic;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.Http.Models;
using AspNetConventions.Http.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Responses.Filters
{
    /// <summary>
    /// Converts the keys of the validation errors that ASP.NET Core writes without the response envelope.
    /// </summary>
    /// <remarks>
    /// The errors of <see cref="HttpValidationProblemDetails"/> and <see cref="SerializableError"/> are plain
    /// dictionaries, so the serializer writes their keys unchanged when
    /// <see cref="JsonSerializationOptions.PreserveDictionaryKeys"/> is enabled. When it is disabled the serializer
    /// converts them, and this filter does nothing. It runs last, so it sees the result that is written.
    /// </remarks>
    internal sealed class ValidationErrorKeysFilter(IOptions<AspNetConventionOptions> options)
        : ConventionOptions(options), IAlwaysRunResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            CreateOptionSnapshot();

            if (!Options.Json.IsEnabled || !Options.Json.PreserveDictionaryKeys)
            {
                return;
            }

            var value = context.Result switch
            {
                ObjectResult objectResult => objectResult.Value,

                // With its own settings, the result does not use the conventions
                JsonResult { SerializerSettings: null } jsonResult => jsonResult.Value,
                _ => null
            };

            switch (value)
            {
                case HttpValidationProblemDetails problem:
                    problem.Errors = ConvertKeys(new ValidationErrors(problem.Errors), context.HttpContext);
                    break;

                case SerializableError modelState when ValidationErrors.FromSerializableError(modelState) is { } errors:
                    modelState.Clear();
                    foreach (var (key, messages) in ConvertKeys(errors, context.HttpContext))
                    {
                        modelState[key] = messages;
                    }

                    break;
            }
        }

        public void OnResultExecuted(ResultExecutedContext context)
        {
        }

        /// <summary>
        /// Converts the keys with the serializer of the application, which knows the explicit JSON names.
        /// </summary>
        private Dictionary<string, string[]> ConvertKeys(ValidationErrors errors, HttpContext httpContext)
        {
            errors.BoundValues = BoundValue.GetAll(httpContext);

            var adapter = Options.Json.GetSerializerAdapter();
            return adapter.Deserialize<Dictionary<string, string[]>>(adapter.Serialize(errors)) ?? errors;
        }
    }
}
