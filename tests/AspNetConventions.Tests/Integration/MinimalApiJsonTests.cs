using System.Net;
using System.Text;
using AspNetConventions.Configuration.Options;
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
/// AddMinimalApiConventions holds the application-wide Minimal API JSON options and the defaults
/// every WithAspNetConventions group starts from. Groups override everything except JSON.
/// </summary>
public class MinimalApiJsonTests
{
    public sealed class EchoRequest
    {
        public string FullName { get; set; } = string.Empty;

        public int AgeInYears { get; set; }
    }

    private const string SnakeBody = """{"full_name":"Ada","age_in_years":36}""";

    private static Task<WebApplication> StartAsync(
        Action<AspNetConventionOptions>? defaults,
        Action<WebApplication> configureApp,
        Action<WebApplicationBuilder>? configureServices = null)
    {
        return TestApp.StartAsync(
            builder =>
            {
                builder.Services.AddMinimalApiConventions(defaults);
                configureServices?.Invoke(builder);
            },
            configureApp);
    }

    private static StringContent Json(string json)
    {
        return new StringContent(json, Encoding.UTF8, "application/json");
    }

    private static void MapEcho(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/Echo", ([FromBody] EchoRequest request) => ApiResults.Ok(request));
    }

    [Fact]
    public async Task RequestBody_UsesTheApplicationWideCasing()
    {
        await using var app = await StartAsync(
            defaults => defaults.Json.CaseStyle = CasingStyle.SnakeCase,
            app => MapEcho(app.MapGroup("api").WithAspNetConventions()));

        var response = await app.GetTestClient().PostAsync(new Uri("/api/echo", UriKind.Relative), Json(SnakeBody));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"full_name\":\"Ada\"", body, StringComparison.Ordinal);
        Assert.Contains("\"age_in_years\":36", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Json_AppliesToEveryGroup_AndToEndpointsOutsideGroups()
    {
        await using var app = await StartAsync(
            defaults => defaults.Json.CaseStyle = CasingStyle.SnakeCase,
            app =>
            {
                MapEcho(app.MapGroup("v1").WithAspNetConventions());
                MapEcho(app.MapGroup("v2").WithAspNetConventions(options => options.Response.IncludeMetadata = false));
                app.MapPost("/plain", ([FromBody] EchoRequest request) => request);
            });

        var client = app.GetTestClient();
        foreach (var path in new[] { "/v1/echo", "/v2/echo", "/plain" })
        {
            var body = await (await client.PostAsync(new Uri(path, UriKind.Relative), Json(SnakeBody)))
                .Content.ReadAsStringAsync();

            Assert.Contains("\"full_name\":\"Ada\"", body, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("case-style")]
    [InlineData("disabled")]
    [InlineData("type-rules")]
    public async Task GroupThatCastsToChangeJson_FailsAtStartup(string change)
    {
        var exception = await Record.ExceptionAsync(async () =>
        {
            await using var app = await StartAsync(
                defaults => defaults.Json.CaseStyle = CasingStyle.SnakeCase,
                app => MapEcho(app.MapGroup("api").WithAspNetConventions(groupOptions =>
                {
                    // IMinimalApiGroupOptions has no Json; only a cast reaches it
                    var options = (AspNetConventionOptions)groupOptions;
                    switch (change)
                    {
                        case "case-style":
                            options.Json.CaseStyle = CasingStyle.CamelCase;
                            break;
                        case "disabled":
                            options.Json.IsEnabled = false;
                            break;
                        default:
                            options.Json.ConfigureTypes = _ => { };
                            break;
                    }
                })));
        });

        var invalidOperation = Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains("AddMinimalApiConventions", invalidOperation.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GroupOptions_DoNotExposeJson()
    {
        Assert.Null(typeof(IMinimalApiGroupOptions).GetProperty(nameof(AspNetConventionOptions.Json)));
        Assert.True(typeof(IMinimalApiGroupOptions).IsAssignableFrom(typeof(AspNetConventionOptions)));
    }

    [Fact]
    public async Task GroupThatCastsOnlyToReadJson_Starts()
    {
        await using var app = await StartAsync(
            defaults => defaults.Json.CaseStyle = CasingStyle.SnakeCase,
            app => MapEcho(app.MapGroup("api").WithAspNetConventions(options =>
                Assert.Equal(CasingStyle.SnakeCase, ((AspNetConventionOptions)options).Json.CaseStyle))));

        var response = await app.GetTestClient().PostAsync(new Uri("/api/echo", UriKind.Relative), Json(SnakeBody));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Groups_InheritDefaults_AndOverrideThemIndependently()
    {
        await using var app = await StartAsync(
            defaults =>
            {
                defaults.Route.CaseStyle = CasingStyle.SnakeCase;
                defaults.Response.IncludeMetadata = true;
            },
            app =>
            {
                app.MapGroup("v1").WithAspNetConventions()
                    .MapGet("/OrderItems", () => ApiResults.Ok(1));
                app.MapGroup("v2").WithAspNetConventions(options => options.Response.IncludeMetadata = false)
                    .MapGet("/OrderItems", () => ApiResults.Ok(2));
            });

        var client = app.GetTestClient();
        var v1 = await client.GetStringAsync(new Uri("/v1/order_items", UriKind.Relative));
        var v2 = await client.GetStringAsync(new Uri("/v2/order_items", UriKind.Relative));

        Assert.Contains("\"metadata\"", v1, StringComparison.Ordinal);
        Assert.DoesNotContain("\"metadata\"", v2, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupErrors_UseTheGroupOptions_AndTheApplicationWideJson()
    {
        await using var app = await StartAsync(
            defaults => defaults.Json.CaseStyle = CasingStyle.SnakeCase,
            app =>
            {
                app.MapGroup("v1").WithAspNetConventions(options => options.Response.ErrorResponse.DefaultErrorType = "V1_ERROR")
                    .MapGet("/Throw", IResult () => throw new BadImageFormatException("Nothing maps this."));
                app.MapGroup("v2").WithAspNetConventions(options => options.Response.ErrorResponse.DefaultErrorType = "V2_ERROR")
                    .MapGet("/Throw", IResult () => throw new BadImageFormatException("Nothing maps this."));
            });

        var client = app.GetTestClient();
        var v1 = await client.GetAsync(new Uri("/v1/throw", UriKind.Relative));
        var v2 = await client.GetAsync(new Uri("/v2/throw", UriKind.Relative));
        var v1Body = await v1.Content.ReadAsStringAsync();
        var v2Body = await v2.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, v1.StatusCode);
        Assert.Contains("V1_ERROR", v1Body, StringComparison.Ordinal);
        Assert.Contains("V2_ERROR", v2Body, StringComparison.Ordinal);
        Assert.Contains("\"status_code\"", v1Body, StringComparison.Ordinal);
        Assert.DoesNotContain("\"statusCode\"", v1Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupErrors_DiscardHeadersSetBeforeTheFailure()
    {
        await using var app = await StartAsync(
            defaults: null,
            app => app.MapGroup("api").WithAspNetConventions()
                .MapGet("/Fail", IResult (HttpContext context) =>
                {
                    context.Response.Headers.Location = "/somewhere";
                    throw new BadImageFormatException("Nothing maps this.");
                }));

        var response = await app.GetTestClient().GetAsync(new Uri("/api/fail", UriKind.Relative));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task MvcJson_StaysSeparateFromMinimalApiJson()
    {
        await using var app = await StartAsync(
            defaults => defaults.Json.CaseStyle = CasingStyle.CamelCase,
            app =>
            {
                app.MapControllers();
                MapEcho(app.MapGroup("minimal").WithAspNetConventions());
            },
            builder => builder.AddControllersWithConventions(options => options.Json.CaseStyle = CasingStyle.SnakeCase));

        var response = await app.GetTestClient().PostAsync(
            new Uri("/minimal/echo", UriKind.Relative),
            Json("""{"fullName":"Ada","ageInYears":36}"""));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"fullName\":\"Ada\"", body, StringComparison.Ordinal);
        Assert.Contains("\"statusCode\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NestedGroups_ApplyTheirOwnConventions()
    {
        await using var app = await StartAsync(
            defaults => defaults.Route.CaseStyle = CasingStyle.KebabCase,
            app => app.MapGroup("Api").MapGroup("V2").WithAspNetConventions()
                .MapGet("/OrderItems/{orderId}", (string orderId) => ApiResults.Ok(orderId)));

        var response = await app.GetTestClient().GetAsync(new Uri("/api/v2/order-items/7", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
