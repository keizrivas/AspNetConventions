using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for <c>Route.RazorPages.PreserveExplicitBindingNames</c>.
/// </summary>
public class RazorPagesPreserveExplicitNamesTests
{
    private const string PreservedQuery =
        "?source_device=mobile&price-filter.min_price=1&price-filter.max-price=9&sort_by=name&page-token=t";

    private const string ConvertedQuery =
        "?source-device=mobile&price-filter.min-price=1&price-filter.max-price=9&sort-by=name&page-token=t";

    private static string? GetTemplate(WebApplication app, string page)
        => app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RequiredValues.TryGetValue("page", out var value) && Equals(value, page))
            .RoutePattern.RawText;

    [Fact]
    public async Task Enabled_PreservesExplicitNames_AndConvertsTheRest()
    {
        await using var app = await RazorPagesTestExtensions.StartPagesAsync(o => o.Route.RazorPages.PreserveExplicitBindingNames = true);

        var body = await app.GetTestClient().GetStringAsync(
            new Uri("/probe-explicit/5/g1" + PreservedQuery, UriKind.Relative));

        Assert.Equal("probe-explicit/{user_id:int}/{group-id?}", GetTemplate(app, "/ProbeExplicit"));
        Assert.Equal("5|g1|mobile|1|9|name|t", body);
    }

    [Fact]
    public async Task Disabled_ConvertsExplicitNames()
    {
        await using var app = await RazorPagesTestExtensions.StartPagesAsync(_ => { });

        var body = await app.GetTestClient().GetStringAsync(
            new Uri("/probe-explicit/5/g1" + ConvertedQuery, UriKind.Relative));

        Assert.Equal("probe-explicit/{user-id:int}/{group-id?}", GetTemplate(app, "/ProbeExplicit"));
        Assert.Equal("5|g1|mobile|1|9|name|t", body);
    }

    [Fact]
    public async Task ControllersOption_DoesNotAffectRazorPages()
    {
        await using var app = await RazorPagesTestExtensions.StartPagesAsync(o => o.Route.Controllers.PreserveExplicitBindingNames = true);

        var body = await app.GetTestClient().GetStringAsync(
            new Uri("/probe-explicit/5/g1" + ConvertedQuery, UriKind.Relative));

        Assert.Equal("probe-explicit/{user-id:int}/{group-id?}", GetTemplate(app, "/ProbeExplicit"));
        Assert.Equal("5|g1|mobile|1|9|name|t", body);
    }
}
