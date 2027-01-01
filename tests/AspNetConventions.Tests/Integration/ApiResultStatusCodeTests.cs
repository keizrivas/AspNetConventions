using System.Net;
using System.Text.Json;
using AspNetConventions.Http;
using AspNetConventions.Http.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace AspNetConventions.Tests.Integration;

[ApiController]
[Route("status-probe")]
public sealed class ApiResultStatusProbeController : ControllerBase
{
    private ApiResult<ValidationProblemDetails> Invalid()
    {
        ModelState.AddModelError("FirstName", "message");
        return ApiResults.BadRequest(ModelState);
    }

    [HttpGet("invalid-action-result")]
    public ActionResult InvalidActionResult() => Invalid();

    [HttpGet("invalid-api-result")]
    public ApiResult InvalidApiResult() => Invalid();

    [HttpGet("invalid-typed")]
    public ActionResult<ApiResult> InvalidTyped() => Invalid();

    [HttpGet("custom")]
    public ActionResult Custom(string? message, string? type)
    {
        ModelState.Clear();
        ModelState.AddModelError("FirstName", "message");
        return ApiResults.BadRequest(ModelState, message, type);
    }

    [HttpGet("custom-problem")]
    public ActionResult CustomProblem(string? message, string? type)
        => ApiResults.BadRequest(new ProblemDetails { Detail = "The detail" }, message, type);

    [HttpGet("custom-page")]
    public ActionResult CustomPage(string? message, string? type)
        => ApiResults.Custom(new CollectionResult<int>([1], 1), HttpStatusCode.OK, message, type);

    [HttpGet("not-found")]
    public ApiResult Missing() => ApiResults.NotFound("gone");

    [HttpGet("created")]
    public ApiResult Created1() => ApiResults.Created(1);

    [HttpGet("ok")]
    public ApiResult Ok1() => ApiResults.Ok(1);
}

/// <summary>
/// The status code of an <see cref="ApiResult"/> does not depend on the return type of the action.
/// </summary>
public class ApiResultStatusCodeTests
{
    [Theory]
    [InlineData("custom", "One or more validation errors occurred.", "VALIDATION_ERROR")]
    [InlineData("custom?message=Mine", "Mine", "VALIDATION_ERROR")]
    [InlineData("custom?type=MY_TYPE", "One or more validation errors occurred.", "MY_TYPE")]
    [InlineData("custom?message=Mine&type=MY_TYPE", "Mine", "MY_TYPE")]
    [InlineData("custom?message=Mine&type=CLIENT_ERROR", "Mine", "CLIENT_ERROR")]
    [InlineData("custom-problem", "The detail", null)]
    [InlineData("custom-problem?message=Mine&type=MY_TYPE", "Mine", "MY_TYPE")]
    [InlineData("custom-page?message=Mine", "Mine", null)]
    public async Task ExplicitMessageAndType_AreKept(string path, string message, string? type)
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(),
            app => app.MapControllers());

        using var response = await app.GetTestClient().GetAsync(new Uri("status-probe/" + path, UriKind.Relative));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(message, json.RootElement.GetProperty("message").GetString());
        if (type is not null)
        {
            Assert.Equal(type, json.RootElement.GetProperty("type").GetString());
        }
    }

    [Theory]
    [InlineData("invalid-action-result", HttpStatusCode.BadRequest)]
    [InlineData("invalid-api-result", HttpStatusCode.BadRequest)]
    [InlineData("invalid-typed", HttpStatusCode.BadRequest)]
    [InlineData("not-found", HttpStatusCode.NotFound)]
    [InlineData("created", HttpStatusCode.Created)]
    [InlineData("ok", HttpStatusCode.OK)]
    public async Task StatusCode_IsTheOneOfTheResult(string path, HttpStatusCode expected)
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(),
            app => app.MapControllers());

        using var response = await app.GetTestClient().GetAsync(new Uri("status-probe/" + path, UriKind.Relative));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        var isSuccess = (int)expected < 400;
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal((int)expected, json.RootElement.GetProperty("statusCode").GetInt32());
        Assert.Equal(isSuccess ? "success" : "failure", json.RootElement.GetProperty("status").GetString());
        Assert.Equal(!isSuccess, json.RootElement.TryGetProperty("errors", out _));
    }
}
