using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Http.Models;
using AspNetConventions.Http.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Serialization
{
    /// <summary>
    /// Converts the keys of the validation errors that Minimal APIs write without the response envelope, when
    /// <see cref="JsonSerializationOptions.PreserveDictionaryKeys"/> is enabled.
    /// </summary>
    /// <param name="options">The options monitor that holds the Minimal API defaults.</param>
    /// <param name="httpContextAccessor">Gives access to the types that the current endpoint binds.</param>
    /// <remarks>
    /// The automatic validation of ASP.NET Core runs outside the filters of the route group, and may write the
    /// response itself, so an endpoint filter does not see its errors. It always writes them with these options.
    /// This runs after every other configuration, because <c>AddProblemDetails()</c> adds its own type resolver.
    /// </remarks>
    internal sealed class MinimalApiValidationErrorsSetup(
        IOptionsMonitor<AspNetConventionOptions> options,
        IHttpContextAccessor httpContextAccessor)
        : IPostConfigureOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>
    {
        public void PostConfigure(string? name, Microsoft.AspNetCore.Http.Json.JsonOptions jsonOptions)
        {
            ArgumentNullException.ThrowIfNull(jsonOptions);

            // When it is disabled, the serializer converts the keys like those of any other dictionary
            var json = options.Get(AspNetConventionsExtensions.MinimalApiOptionsName).Json;
            if (!json.IsEnabled || !json.PreserveDictionaryKeys)
            {
                return;
            }

            var resolvers = jsonOptions.SerializerOptions.TypeInfoResolverChain;
            for (var i = 0; i < resolvers.Count; i++)
            {
                resolvers[i] = resolvers[i].WithAddedModifier(ConvertErrorKeys);
            }
        }

        private void ConvertErrorKeys(JsonTypeInfo typeInfo)
        {
            if (!typeof(HttpValidationProblemDetails).IsAssignableFrom(typeInfo.Type))
            {
                return;
            }

            foreach (var property in typeInfo.Properties)
            {
                if (property.PropertyType == typeof(IDictionary<string, string[]>) && property.Get is { } getErrors)
                {
                    property.Get = problem => getErrors(problem) is IDictionary<string, string[]> errors
                        ? ConvertKeys(errors, typeInfo.Options)
                        : null;
                }
            }
        }

        /// <summary>
        /// Creates a copy of the errors with the keys that a wrapped response would have.
        /// </summary>
        private Dictionary<string, string[]>? ConvertKeys(
            IDictionary<string, string[]> errors,
            JsonSerializerOptions serializerOptions)
        {
            var validationErrors = new ValidationErrors(errors);
            if (httpContextAccessor.HttpContext is { } httpContext)
            {
                validationErrors.BoundValues = BoundValue.GetAll(httpContext);
            }

            return JsonSerializer.Deserialize<Dictionary<string, string[]>>(
                JsonSerializer.SerializeToUtf8Bytes(validationErrors, serializerOptions),
                serializerOptions);
        }
    }
}
