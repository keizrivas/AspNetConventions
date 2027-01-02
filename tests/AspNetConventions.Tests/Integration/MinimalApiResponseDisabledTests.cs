using System.Net;
using AspNetConventions.Extensions;
using AspNetConventions.Http;
using AspNetConventions.Http.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// Tests that <c>Response.IsEnabled = false</c> leaves the responses of Minimal API endpoints as they are.
/// </summary>
public class MinimalApiResponseDisabledTests
{
    private static Task<WebApplication> StartAsync(bool disableForEveryGroup = false)
    {
        return TestApp.StartAsync(
            builder => builder.Services.AddMinimalApiConventions(
                options => options.Response.IsEnabled = !disableForEveryGroup),
            app =>
            {
                var off = app.MapGroup("off").WithAspNetConventions(options => options.Response.IsEnabled = false);
                MapEndpoints(off);
                MapEndpoints(off.MapGroup("on").WithAspNetConventions(options => options.Response.IsEnabled = true));
                MapEndpoints(app.MapGroup("default").WithAspNetConventions());

                var outer = app.MapGroup("outer").WithAspNetConventions();
                MapEndpoints(outer.MapGroup("plain"));
                MapEndpoints(outer.MapGroup("off")
                    .WithAspNetConventions(options => options.Response.IsEnabled = false));
                MapEndpoints(outer.MapGroup("hook").WithAspNetConventions(options =>
                    options.Response.Hooks.ShouldWrapResponseAsync = (_, _) => Task.FromResult(false)));
            });
    }

    private static void MapEndpoints(RouteGroupBuilder group)
    {
        group.MapGet("/ok", () => Results.Ok(new { Id = 1 }));
        group.MapGet("/object", () => new { Id = 1 });
        group.MapGet("/text", () => Results.Text("hello"));
        group.MapGet("/created", () => Results.Created("/orders/1", new { Id = 1 }));
        group.MapGet("/no-content", () => Results.NoContent());
        group.MapGet("/not-found", () => Results.NotFound());
        group.MapGet("/api-result", () => ApiResults.Created(new { Id = 1 }, "Created"));
        group.MapGet("/http-api-result", () => ApiResults.Created(new { Id = 1 }, "Created").ToHttpResult());
        group.MapGet("/union", Results<HttpApiResult<string>, NotFound> () =>
            ApiResults.Accepted<string>("queued", "Accepted").ToHttpResult());
        group.MapGet("/created-api-result", () => Results.Created("/orders/1", ApiResults.Ok(new { Id = 1 })));
        group.MapGet("/empty-api-result", () => ApiResults.NotFound("Not found"));
        group.MapGet("/problem", () => Results.Problem("Details", statusCode: 409));
        group.MapGet("/throw", string () => throw new InvalidOperationException("Failure"));
    }

    private static async Task<(HttpResponseMessage Response, string Body)> GetAsync(WebApplication app, string path)
    {
        var response = await app.GetTestClient().GetAsync(new Uri(path, UriKind.Relative));
        return (response, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("ok", HttpStatusCode.OK, "{\"id\":1}")]
    [InlineData("object", HttpStatusCode.OK, "{\"id\":1}")]
    [InlineData("text", HttpStatusCode.OK, "hello")]
    [InlineData("created", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("no-content", HttpStatusCode.NoContent, "")]
    [InlineData("not-found", HttpStatusCode.NotFound, "")]
    [InlineData("api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("http-api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("created-api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("union", HttpStatusCode.Accepted, "\"queued\"")]
    [InlineData("empty-api-result", HttpStatusCode.NotFound, "")]
    public async Task Disabled_ReturnsTheBareResponse(string endpoint, HttpStatusCode statusCode, string expected)
    {
        await using var app = await StartAsync();

        var (response, body) = await GetAsync(app, $"/off/{endpoint}");

        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal(expected, body);
    }

    [Fact]
    public async Task Disabled_KeepsHeadersAndContentTypes()
    {
        await using var app = await StartAsync();

        var (created, _) = await GetAsync(app, "/off/created");
        var (text, _) = await GetAsync(app, "/off/text");
        var (problem, body) = await GetAsync(app, "/off/problem");

        Assert.Equal("/orders/1", created.Headers.Location?.OriginalString);
        Assert.Equal(
            "/orders/1",
            (await GetAsync(app, "/off/created-api-result")).Response.Headers.Location?.OriginalString);
        Assert.Equal("text/plain", text.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Conflict, problem.StatusCode);
        Assert.Equal("application/problem+json", problem.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"detail\":\"Details\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Disabled_OnlyAffectsItsGroup()
    {
        await using var app = await StartAsync();

        Assert.Contains("\"data\":{\"id\":1}", (await GetAsync(app, "/default/ok")).Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ok", "{\"id\":1}")]
    [InlineData("text", "hello")]
    [InlineData("api-result", "{\"id\":1}")]
    public async Task NestedGroup_CanTurnWrappingOff(string endpoint, string expected)
    {
        await using var app = await StartAsync();

        Assert.Equal(expected, (await GetAsync(app, $"/outer/off/{endpoint}")).Body);
    }

    [Fact]
    public async Task NestedGroup_CanTurnWrappingOn()
    {
        await using var app = await StartAsync();

        Assert.Equal("{\"id\":1}", (await GetAsync(app, "/off/ok")).Body);

        var (_, body) = await GetAsync(app, "/off/on/ok");
        Assert.StartsWith("{\"status\":\"success\"", body, StringComparison.Ordinal);
        Assert.Contains("\"data\":{\"id\":1}", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NestedGroup_CanSkipWrappingWithTheHook()
    {
        await using var app = await StartAsync();

        Assert.Equal("{\"id\":1}", (await GetAsync(app, "/outer/hook/ok")).Body);
    }

    [Fact]
    public async Task NestedGroupWithoutConventions_UsesTheOuterGroup()
    {
        await using var app = await StartAsync();

        Assert.Contains("\"data\":{\"id\":1}", (await GetAsync(app, "/outer/plain/ok")).Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DisabledInTheDefaults_AppliesToEveryGroup()
    {
        await using var app = await StartAsync(disableForEveryGroup: true);

        Assert.Equal("{\"id\":1}", (await GetAsync(app, "/default/ok")).Body);
    }

    [Fact]
    public async Task Disabled_StillHandlesExceptions()
    {
        await using var app = await StartAsync();

        var (response, body) = await GetAsync(app, "/off/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("\"status\":\"failure\"", body, StringComparison.Ordinal);
    }
}
