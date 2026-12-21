using System.Net;
using AspNetConventions.Core.Enums;
using AspNetConventions.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for Minimal API behaviour reported in the harness findings.
/// </summary>
public class MinimalApiFindingsTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(
        Action<RouteGroupBuilder> map,
        bool preserveExplicitBindingNames = false,
        Action<WebApplicationBuilder>? configureServices = null,
        Action<AspNetConventions.Configuration.Options.IMinimalApiGroupOptions>? configure = null)
    {
        var app = await TestApp.StartAsync(
            builder =>
            {
                builder.Services.AddMinimalApiConventions();
                configureServices?.Invoke(builder);
            },
            app =>
        {
            var api = app.MapGroup("api").WithAspNetConventions(options =>
            {
                options.Route.CaseStyle = CasingStyle.KebabCase;
                options.Route.MinimalApi.TransformRouteParameters = true;
                options.Route.MinimalApi.PreserveExplicitBindingNames = preserveExplicitBindingNames;
                configure?.Invoke(options);
            });

            map(api);
        });

        return (app, app.GetTestClient());
    }

    private static IEnumerable<string?> GetRoutePatterns(WebApplication app)
    {
        return app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText);
    }

    [Fact]
    public async Task TransformedRouteParameter_BindsPlainHandlerParameter()
    {
        var (app, client) = await StartAsync(api =>
            api.MapGet("/GetUserById/{userId:int}", (int userId) => Results.Ok(new { userId })));
        await using var _ = app;

        Assert.Contains("api/get-user-by-id/{user-id:int}", GetRoutePatterns(app));

        var response = await client.GetAsync(new Uri("/api/get-user-by-id/77", UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"userId\":77", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TransformedRouteParameter_StillReadableByTransformedName()
    {
        var (app, client) = await StartAsync(api =>
            api.MapGet("/Weather/{cityName}", (HttpContext context) =>
                Results.Ok(new { city = context.Request.RouteValues["city-name"]?.ToString() })));
        await using var _ = app;

        var body = await client.GetStringAsync(new Uri("/api/weather/paris", UriKind.Relative));

        Assert.Contains("\"city\":\"paris\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExplicitBindingName_WithPreserveExplicitBindingNames_KeepsParameterName()
    {
        var (app, client) = await StartAsync(
            api => api.MapGet("/Orders/{orderId}", ([FromRoute(Name = "orderId")] int id) => Results.Ok(new { id })),
            preserveExplicitBindingNames: true);
        await using var _ = app;

        Assert.Contains("api/orders/{orderId}", GetRoutePatterns(app));

        var body = await client.GetStringAsync(new Uri("/api/orders/12", UriKind.Relative));
        Assert.Contains("\"id\":12", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExplicitBindingName_WithoutPreserveExplicitBindingNames_IsTransformedAndBinds()
    {
        var (app, client) = await StartAsync(api =>
            api.MapGet("/Orders/{orderId}", ([FromRoute(Name = "orderId")] int id) => Results.Ok(new { id })));
        await using var _ = app;

        Assert.Contains("api/orders/{order-id}", GetRoutePatterns(app));

        var body = await client.GetStringAsync(new Uri("/api/orders/12", UriKind.Relative));
        Assert.Contains("\"id\":12", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CatchAllParameter_KeepsMarker_AndBinds()
    {
        var (app, client) = await StartAsync(api =>
            api.MapGet("/FileTree/{*remainingPath}", (string? remainingPath) => Results.Ok(new { remainingPath })));
        await using var _ = app;

        Assert.Contains("api/file-tree/{*remaining-path}", GetRoutePatterns(app));

        var body = await client.GetStringAsync(new Uri("/api/file-tree/a/b/c", UriKind.Relative));
        Assert.Contains("\"remainingPath\":\"a/b/c\"", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("api/metrics/*")]
    [InlineData("/api/metrics/*")]
    [InlineData("*/metrics/*")]
    [InlineData("/api/metrics/RequestCount/")]
    public async Task ExcludeRoutePatterns_MatchTheFullTemplate(string pattern)
    {
        var (app, client) = await StartAsync(
            api => api.MapGet("/metrics/RequestCount", () => Results.Ok(42)),
            configure: options => options.Route.MinimalApi.ExcludeRoutePatterns.Add(pattern));
        await using var _ = app;

        Assert.Contains("api/metrics/RequestCount", GetRoutePatterns(app));

        var response = await client.GetAsync(new Uri("/api/metrics/RequestCount", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ExcludeRoutePatterns_WithoutTheGroupPrefix_DoNotMatch()
    {
        var (app, _) = await StartAsync(
            api => api.MapGet("/metrics/RequestCount", () => Results.Ok(42)),
            configure: options => options.Route.MinimalApi.ExcludeRoutePatterns.Add("/metrics/*"));
        await using var _ = app;

        Assert.Contains("api/metrics/request-count", GetRoutePatterns(app));
    }

    [Fact]
    public async Task BareApiResult_IsWrapped_WithValue()
    {
        var (app, client) = await StartAsync(api =>
        {
            api.MapGet("/Ok", () => ApiResults.Ok(new { orderId = 4 }, "Retrieved."));
            api.MapGet("/Conflict", () => ApiResults.Conflict(new { name = "dup" }, "Name already exists."));
        });
        await using var _ = app;

        var ok = await client.GetAsync(new Uri("/api/ok", UriKind.Relative));
        var okBody = await ok.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Contains("\"orderId\":4", okBody, StringComparison.Ordinal);
        Assert.Contains("Retrieved.", okBody, StringComparison.Ordinal);

        var conflict = await client.GetAsync(new Uri("/api/conflict", UriKind.Relative));
        var conflictBody = await conflict.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains("Name already exists.", conflictBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HttpApiResult_UsesTheApiResultStatusCode()
    {
        var (app, client) = await StartAsync(api =>
            api.MapGet("/Conflict", () => ApiResults.Conflict(new { name = "dup" }, "Name already exists.").ToHttpResult()));
        await using var _ = app;

        var response = await client.GetAsync(new Uri("/api/conflict", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task GroupExceptions_UseGroupOptions_WhenMvcIsAlsoConfigured()
    {
        var (app, client) = await StartAsync(
            api => api.MapGet("/Throw", IResult () => throw new BadImageFormatException("Nothing maps this.")),
            configureServices: builder => builder.AddControllersWithConventions(options =>
                options.Response.ErrorResponse.DefaultErrorType = "MVC_ERROR"),
            configure: options =>
            {
                options.Response.ErrorResponse.DefaultErrorType = "MINIMAL_ERROR";
                options.Response.IncludeMetadata = false;
            });
        await using var _ = app;

        var response = await client.GetAsync(new Uri("/api/throw", UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("MINIMAL_ERROR", body, StringComparison.Ordinal);
        Assert.DoesNotContain("MVC_ERROR", body, StringComparison.Ordinal);
        Assert.DoesNotContain("metadata", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExcludedStatusCode_IsRethrown()
    {
        var (app, client) = await StartAsync(
            api => api.MapGet("/Teapot", IResult () => throw new TeapotException()),
            configure: options =>
            {
                options.ExceptionHandling.Mappers.Add(new TeapotExceptionMapper());
                options.ExceptionHandling.ExcludeStatusCodes.Add((HttpStatusCode)418);
            });
        await using var _ = app;

        var exception = await Record.ExceptionAsync(() => client.GetAsync(new Uri("/api/teapot", UriKind.Relative)));

        Assert.IsType<TeapotException>(exception);
    }
}
