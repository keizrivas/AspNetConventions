using System.Net;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using AspNetConventions.Extensions;
using AspNetConventions.Http;
using AspNetConventions.Http.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

[ApiController]
[Route("wrap-probe")]
public sealed class WrapProbeController : ControllerBase
{
    [HttpGet("ok")]
    public IActionResult GetOk() => Ok(new { Id = 1 });

    [HttpGet("object")]
    public object GetObject() => new { Id = 1 };

    [HttpGet("created")]
    public IActionResult GetCreated() => Created(new Uri("/orders/1", UriKind.Relative), new { Id = 1 });

    [HttpGet("no-content")]
    public IActionResult GetNoContent() => NoContent();

    [HttpGet("problem")]
    public IActionResult GetProblem() => Problem("Details", statusCode: 409);

    [HttpGet("api-result")]
    public ActionResult GetApiResult() => ApiResults.Created(new { Id = 1 }, "Created");

    [HttpGet("declared-api-result")]
    public ApiResult GetDeclaredApiResult() => ApiResults.Created(new { Id = 1 }, "Created");

    [HttpGet("accepted-api-result")]
    public IActionResult GetAcceptedApiResult() => Accepted(ApiResults.Ok(new { Id = 1 }));

    [HttpGet("empty-api-result")]
    public ActionResult GetEmptyApiResult() => ApiResults.NotFound("Not found");
}

/// <summary>
/// Tests that responses skipped by the <c>ShouldWrapResponseAsync</c> hook are sent as they are.
/// </summary>
public class ShouldWrapResponseTests
{
    private static void SkipLegacy(ResponseFormattingOptions options)
    {
        options.Hooks.ShouldWrapResponseAsync = (_, request) =>
            Task.FromResult(request.HttpContext.Request.Headers["X-Legacy"].Count == 0);
    }

    private static Task<WebApplication> StartAsync(string platform)
    {
        return platform == "mvc"
            ? TestApp.StartAsync(
                builder => builder.AddControllersWithConventions(options => SkipLegacy(options.Response)),
                app => app.MapControllers())
            : TestApp.StartAsync(
                builder => builder.Services.AddMinimalApiConventions(),
                app =>
                {
                    var group = app.MapGroup("wrap-probe")
                        .WithAspNetConventions(options => SkipLegacy(options.Response));

                    group.MapGet("/ok", () => Results.Ok(new { Id = 1 }));
                    group.MapGet("/object", () => new { Id = 1 });
                    group.MapGet("/created", () => Results.Created("/orders/1", new { Id = 1 }));
                    group.MapGet("/no-content", () => Results.NoContent());
                    group.MapGet("/problem", () => Results.Problem("Details", statusCode: 409));
                    group.MapGet("/api-result", () => ApiResults.Created(new { Id = 1 }, "Created"));
                    group.MapGet("/empty-api-result", () => ApiResults.NotFound("Not found"));
                    group.MapGet("/text", () => Results.Text("hello"));
                    group.MapGet("/http-api-result", () => ApiResults.Created(new { Id = 1 }).ToHttpResult());
                    group.MapGet("/union", Results<HttpApiResult<string>, NotFound> () =>
                        ApiResults.Accepted<string>("queued", "Accepted").ToHttpResult());
                });
    }

    [Theory]
    [InlineData("ok", HttpStatusCode.OK, "{\"id\":1}")]
    [InlineData("no-content", HttpStatusCode.NoContent, "")]
    [InlineData("api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("declared-api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("accepted-api-result", HttpStatusCode.Accepted, "{\"id\":1}")]
    [InlineData("empty-api-result", HttpStatusCode.NotFound, "")]
    public async Task ResponseDisabledInMvc_ReturnsTheBareResponse(
        string endpoint, HttpStatusCode statusCode, string expected)
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(options => options.Response.IsEnabled = false),
            app => app.MapControllers());

        var (response, body) = await GetAsync(app, endpoint);

        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal(expected, body);
    }

    private static async Task<(HttpResponseMessage Response, string Body)> GetAsync(
        WebApplication app, string endpoint, bool legacy = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"/wrap-probe/{endpoint}", UriKind.Relative));
        if (legacy)
        {
            request.Headers.Add("X-Legacy", "1");
        }

        var response = await app.GetTestClient().SendAsync(request);
        return (response, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("mvc", "ok", HttpStatusCode.OK, "{\"id\":1}")]
    [InlineData("mvc", "object", HttpStatusCode.OK, "{\"id\":1}")]
    [InlineData("mvc", "created", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("mvc", "no-content", HttpStatusCode.NoContent, "")]
    [InlineData("mvc", "api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("mvc", "declared-api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("mvc", "accepted-api-result", HttpStatusCode.Accepted, "{\"id\":1}")]
    [InlineData("mvc", "empty-api-result", HttpStatusCode.NotFound, "")]
    [InlineData("minimal", "ok", HttpStatusCode.OK, "{\"id\":1}")]
    [InlineData("minimal", "object", HttpStatusCode.OK, "{\"id\":1}")]
    [InlineData("minimal", "created", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("minimal", "no-content", HttpStatusCode.NoContent, "")]
    [InlineData("minimal", "api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("minimal", "empty-api-result", HttpStatusCode.NotFound, "")]
    [InlineData("minimal", "text", HttpStatusCode.OK, "hello")]
    [InlineData("minimal", "http-api-result", HttpStatusCode.Created, "{\"id\":1}")]
    [InlineData("minimal", "union", HttpStatusCode.Accepted, "\"queued\"")]
    public async Task Skipped_ReturnsTheBareResponse(
        string platform, string endpoint, HttpStatusCode statusCode, string expected)
    {
        await using var app = await StartAsync(platform);

        var (response, body) = await GetAsync(app, endpoint);

        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal(expected, body);
    }

    [Theory]
    [InlineData("mvc")]
    [InlineData("minimal")]
    public async Task Skipped_KeepsHeadersAndContentTypes(string platform)
    {
        await using var app = await StartAsync(platform);

        var (created, _) = await GetAsync(app, "created");
        var (problem, body) = await GetAsync(app, "problem");

        Assert.Equal("/orders/1", created.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.Conflict, problem.StatusCode);
        Assert.Equal("application/problem+json", problem.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"detail\":\"Details\"", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("mvc")]
    [InlineData("minimal")]
    public async Task OtherRequests_AreStillWrapped(string platform)
    {
        await using var app = await StartAsync(platform);

        Assert.Contains("\"data\":{\"id\":1}", (await GetAsync(app, "ok", legacy: false)).Body, StringComparison.Ordinal);
    }
}
