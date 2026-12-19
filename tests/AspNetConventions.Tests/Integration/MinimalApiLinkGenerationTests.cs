using System.Net;
using AspNetConventions.Core.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// Tests that URLs to Minimal API endpoints with renamed route parameters can be generated with the
/// original parameter names.
/// </summary>
public class MinimalApiLinkGenerationTests
{
    private static Task<WebApplication> StartAsync(Action<WebApplicationBuilder> configureServices)
    {
        return TestApp.StartAsync(configureServices, app =>
        {
            var api = app.UseAspNetConventions("api", options =>
            {
                options.Route.CaseStyle = CasingStyle.KebabCase;
                options.Route.MinimalApi.TransformRouteParameters = true;
            });

            api.MapGet("/Orders/{orderId}", (string orderId) => Results.Ok(orderId)).WithName("GetOrder");
            api.MapPost("/Orders", () => Results.CreatedAtRoute("GetOrder", new { orderId = 7 }));
            api.MapPost("/Results/CreatedAtRouteWithValue",
                () => TypedResults.CreatedAtRoute(new { Id = 8 }, "GetOrder", new { orderId = 8 }));
            api.MapPost("/Results/AcceptedAtRoute", () => Results.AcceptedAtRoute("GetOrder", new { orderId = 9 }));
            api.MapPost("/Results/Created", () => Results.Created("/elsewhere/1", (object?)null));
            api.MapPost("/Results/CreatedWithValue", () => TypedResults.Created("/elsewhere/2", new { Id = 2 }));
            api.MapPost("/Results/Accepted", () => Results.Accepted("/queue/3"));
        });
    }

    private static string? GetLocationPath(HttpResponseMessage response)
    {
        var location = response.Headers.Location;
        return location is { IsAbsoluteUri: true } ? location.AbsolutePath : location?.OriginalString;
    }

    [Fact]
    public async Task GetPathByName_MapsOriginalName_AndKeepsQueryValues()
    {
        await using var app = await StartAsync(builder => builder.Services.AddAspNetConventions());
        var links = app.Services.GetRequiredService<LinkGenerator>();

        Assert.Equal("/api/orders/5", links.GetPathByName("GetOrder", new { orderId = 5 }));
        Assert.Equal("/api/orders/5?pageSize=10", links.GetPathByName("GetOrder", new { orderId = 5, pageSize = 10 }));
    }

    [Fact]
    public async Task GetPathByName_AcceptsTransformedName()
    {
        await using var app = await StartAsync(builder => builder.Services.AddAspNetConventions());
        var links = app.Services.GetRequiredService<LinkGenerator>();

        Assert.Equal("/api/orders/5", links.GetPathByName("GetOrder", new RouteValueDictionary { ["order-id"] = 5 }));
    }

    [Fact]
    public async Task CreatedAtRoute_LocationUsesRenamedParameter()
    {
        await using var app = await StartAsync(builder => builder.Services.AddAspNetConventions());

        var response = await app.GetTestClient().PostAsync(new Uri("/api/orders", UriKind.Relative), content: null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/orders/7", GetLocationPath(response));
    }

    [Theory]
    [InlineData("/api/results/created-at-route-with-value", HttpStatusCode.Created, "/api/orders/8")]
    [InlineData("/api/results/accepted-at-route", HttpStatusCode.Accepted, "/api/orders/9")]
    [InlineData("/api/results/created", HttpStatusCode.Created, "/elsewhere/1")]
    [InlineData("/api/results/created-with-value", HttpStatusCode.Created, "/elsewhere/2")]
    [InlineData("/api/results/accepted", HttpStatusCode.Accepted, "/queue/3")]
    public async Task WrappedResults_KeepLocationHeader(string path, HttpStatusCode expectedStatus, string expectedLocation)
    {
        await using var app = await StartAsync(builder => builder.Services.AddAspNetConventions());

        var response = await app.GetTestClient().PostAsync(new Uri(path, UriKind.Relative), content: null);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal(expectedLocation, GetLocationPath(response));
        Assert.Contains("\"statusCode\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupCaseStyle_IsUsed_EvenWhenMvcUsesAnotherCaseStyle()
    {
        // MVC converts "orderId" to "order_id", which is not a parameter of the kebab-case group.
        await using var app = await StartAsync(builder =>
            builder.AddControllersWithConventions(options => options.Route.CaseStyle = CasingStyle.SnakeCase));
        var links = app.Services.GetRequiredService<LinkGenerator>();

        Assert.Equal("/api/orders/5", links.GetPathByName("GetOrder", new { orderId = 5 }));
    }
}
