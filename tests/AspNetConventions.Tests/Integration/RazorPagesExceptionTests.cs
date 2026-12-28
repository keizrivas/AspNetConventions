using System.Net;
using System.Net.Http.Headers;
using AspNetConventions.Configuration.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for the exceptions thrown by Razor Pages.
/// </summary>
public class RazorPagesExceptionTests
{
    private const string ErrorPage = "error page";
    private const string BrowserAccept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";

    private static Task<WebApplication> StartAsync(Action<AspNetConventionOptions>? configure = null)
        => TestApp.StartAsync(
            builder => builder.Services
                .AddRazorPages()
                .ConfigureApplicationPartManager(manager =>
                    manager.ApplicationParts.Add(new CompiledRazorAssemblyPart(typeof(TestApp).Assembly)))
                .AddAspNetConventions(configure),
            app =>
            {
                app.UseExceptionHandler(errorApp => errorApp.Run(context => context.Response.WriteAsync(ErrorPage)));
                app.MapRazorPages();
            });

    private static async Task<(HttpStatusCode StatusCode, string? ContentType, string Body)> GetAsync(
        WebApplication app, string url, string accept)
    {
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(url, UriKind.Relative));
        request.Headers.Accept.ParseAdd(accept);

        using var response = await client.SendAsync(request);
        return (response.StatusCode, response.Content.Headers.ContentType?.MediaType, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/probe-throw")]
    [InlineData("/probe-throw?handler=Data")]
    public async Task BrowserRequest_UsesTheAppErrorHandling(string url)
    {
        await using var app = await StartAsync();

        var (statusCode, _, body) = await GetAsync(app, url, BrowserAccept);

        Assert.Equal(HttpStatusCode.InternalServerError, statusCode);
        Assert.Equal(ErrorPage, body);
    }

    [Fact]
    public async Task BrowserRequest_RunsTheTryHandleHook()
    {
        var observed = new List<Exception>();
        await using var app = await StartAsync(options =>
            options.ExceptionHandling.Hooks.TryHandleAsync = exception =>
            {
                observed.Add(exception);
                return Task.CompletedTask;
            });

        await GetAsync(app, "/probe-throw", BrowserAccept);

        Assert.IsType<KeyNotFoundException>(Assert.Single(observed));
    }

    [Theory]
    [InlineData("/probe-throw")]
    [InlineData("/probe-throw?handler=Data")]
    public async Task JsonRequest_ReturnsTheJsonErrorResponse(string url)
    {
        await using var app = await StartAsync();

        var (statusCode, contentType, body) = await GetAsync(app, url, "application/json");

        Assert.Equal(HttpStatusCode.InternalServerError, statusCode);
        Assert.Equal("application/json", contentType);
        Assert.Contains("\"UNEXPECTED_ERROR\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("for this key", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/probe-throw")]
    [InlineData("/probe-throw?handler=Data")]
    public async Task JsonRequest_WithMappedException_ReturnsTheMappedJsonErrorResponse(string url)
    {
        await using var app = await StartAsync(options =>
            options.ExceptionHandling.Map<KeyNotFoundException>(HttpStatusCode.NotFound, "NOT_FOUND"));

        var (statusCode, contentType, body) = await GetAsync(app, url, "application/json");

        Assert.Equal(HttpStatusCode.NotFound, statusCode);
        Assert.Equal("application/json", contentType);
        Assert.Contains("\"NOT_FOUND\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task JsonRequest_WithExcludedException_UsesTheAppErrorHandling()
    {
        await using var app = await StartAsync(options =>
            options.ExceptionHandling.ExcludeException.Add(typeof(KeyNotFoundException)));

        var (statusCode, _, body) = await GetAsync(app, "/probe-throw", "application/json");

        Assert.Equal(HttpStatusCode.InternalServerError, statusCode);
        Assert.Equal(ErrorPage, body);
    }

    [Fact]
    public async Task JsonRequest_WithExceptionHandlingDisabled_UsesTheAppErrorHandling()
    {
        await using var app = await StartAsync(options => options.ExceptionHandling.IsEnabled = false);

        var (statusCode, _, body) = await GetAsync(app, "/probe-throw", "application/json");

        Assert.Equal(HttpStatusCode.InternalServerError, statusCode);
        Assert.Equal(ErrorPage, body);
    }

    [Theory]
    [InlineData(BrowserAccept)]
    [InlineData("application/json")]
    public async Task ExceptionWhileRendering_UsesTheAppErrorHandling(string accept)
    {
        await using var app = await StartAsync();

        var (statusCode, _, body) = await GetAsync(app, "/probe-throw-in-view", accept);

        Assert.Equal(HttpStatusCode.InternalServerError, statusCode);
        Assert.Equal(ErrorPage, body);
    }
}
