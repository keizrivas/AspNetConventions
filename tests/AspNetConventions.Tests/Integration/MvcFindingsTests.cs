using System.Net;
using System.Text.Json;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for MVC behaviour reported in the harness findings.
/// </summary>
public class MvcFindingsTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(
        Action<AspNetConventionOptions>? configure = null)
    {
        var app = await TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(options =>
            {
                options.Route.CaseStyle = CasingStyle.KebabCase;
                configure?.Invoke(options);
            }),
            app => app.MapControllers());

        return (app, app.GetTestClient());
    }

    [Fact]
    public async Task UrlGeneration_MapsOriginalRouteValueNames_ToTransformedParameters()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        var body = await client.GetStringAsync(new Uri("/findings-probe/user-link", UriKind.Relative));

        Assert.Contains("\"/findings-probe/users/5\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExcludedStatusCode_IsRethrown()
    {
        var (app, client) = await StartAsync(options =>
        {
            options.ExceptionHandling.Mappers.Add(new TeapotExceptionMapper());
            options.ExceptionHandling.ExcludeStatusCodes.Add((HttpStatusCode)418);
        });
        await using var _ = app;

        var exception = await Record.ExceptionAsync(() => client.GetAsync(new Uri("/findings-probe/teapot", UriKind.Relative)));

        Assert.IsType<TeapotException>(exception);
    }

    [Fact]
    public async Task MappedStatusCode_IsHandled_WhenNotExcluded()
    {
        var (app, client) = await StartAsync(options =>
            options.ExceptionHandling.Mappers.Add(new TeapotExceptionMapper()));
        await using var _ = app;

        var response = await client.GetAsync(new Uri("/findings-probe/teapot", UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal((HttpStatusCode)418, response.StatusCode);
        Assert.Contains("TEAPOT", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SerializationFailure_ReturnsErrorEnvelope()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        var response = await client.GetAsync(new Uri("/findings-probe/invalid-number", UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("{", body, StringComparison.Ordinal);
        Assert.Contains("\"status\":\"failure\"", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(true, "Value cannot be null. (Parameter 'userIdentifier')")]
    [InlineData(false, "An unexpected error occurred.")]
    public async Task BuiltInMapper_ExposesMessage_OnlyWithExceptionDetails(bool includeDetails, string expectedMessage)
    {
        var (app, client) = await StartAsync(options =>
            options.Response.ErrorResponse.IncludeExceptionDetails = includeDetails);
        await using var _ = app;

        var response = await client.GetAsync(new Uri("/findings-probe/argument-null", UriKind.Relative));
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expectedMessage, document.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task ApiResults_MessageOnlyOverload_IsWrapped()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        var response = await client.GetAsync(new Uri("/findings-probe/bad-request-message", UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Invalid request parameters.", body, StringComparison.Ordinal);
    }
}
