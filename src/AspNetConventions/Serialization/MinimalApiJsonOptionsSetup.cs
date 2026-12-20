using System;
using System.Text.Json;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Extensions;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Serialization
{
    /// <summary>
    /// Applies the Minimal API JSON options configured in
    /// <see cref="AspNetConventionsExtensions.AddMinimalApiConventions"/> to the application-wide
    /// <see cref="Microsoft.AspNetCore.Http.Json.JsonOptions"/>.
    /// </summary>
    /// <param name="options">The options monitor that holds the Minimal API defaults.</param>
    /// <remarks>
    /// ASP.NET Core reads request bodies and writes responses of every Minimal API endpoint with these options.
    /// They are configured through the options system, so they are ready before the first endpoint is built.
    /// </remarks>
    internal sealed class MinimalApiJsonOptionsSetup(IOptionsMonitor<AspNetConventionOptions> options)
        : IConfigureOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>
    {
        private readonly IOptionsMonitor<AspNetConventionOptions> _options
            = options ?? throw new ArgumentNullException(nameof(options));

        public void Configure(Microsoft.AspNetCore.Http.Json.JsonOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);

            var json = _options.Get(AspNetConventionsExtensions.MinimalApiOptionsName).Json;
            if (!json.IsEnabled)
            {
                return;
            }

            if (json.GetSerializerOptions() is JsonSerializerOptions serializerOptions)
            {
                options.SerializerOptions.ApplyFrom(serializerOptions);
            }
        }
    }
}
