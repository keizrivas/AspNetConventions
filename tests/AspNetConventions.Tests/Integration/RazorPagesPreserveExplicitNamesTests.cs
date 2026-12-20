using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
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
        "?source_device=mobile&probe-filter.min_price=1&probe-filter.max-price=9&sort_by=name&page-token=t";

    private const string ConvertedQuery =
        "?source-device=mobile&probe-filter.min-price=1&probe-filter.max-price=9&sort-by=name&page-token=t";

    private static Task<WebApplication> StartAsync(Action<AspNetConventionOptions> configure)
        => TestApp.StartAsync(
            builder => builder.Services
                .AddRazorPages()
                .ConfigureApplicationPartManager(manager =>
                    manager.ApplicationParts.Add(new CompiledRazorAssemblyPart(typeof(TestApp).Assembly)))
                .AddAspNetConventions(options =>
                {
                    options.Route.CaseStyle = CasingStyle.KebabCase;
                    configure(options);
                }),
            app => app.MapRazorPages());

    private static string? GetTemplate(WebApplication app, string page)
        => app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RequiredValues.TryGetValue("page", out var value) && Equals(value, page))
            .RoutePattern.RawText;

    [Fact]
    public async Task Enabled_PreservesExplicitNames_AndConvertsTheRest()
    {
        await using var app = await StartAsync(o => o.Route.RazorPages.PreserveExplicitBindingNames = true);

        var body = await app.GetTestClient().GetStringAsync(
            new Uri("/preserved-probe/5/g1" + PreservedQuery, UriKind.Relative));

        Assert.Equal("preserved-probe/{user_id:int}/{group-id?}", GetTemplate(app, "/PreservedProbe"));
        Assert.Equal("5|g1|mobile|1|9|name|t", body);
    }

    [Fact]
    public async Task Disabled_ConvertsExplicitNames()
    {
        await using var app = await StartAsync(_ => { });

        var body = await app.GetTestClient().GetStringAsync(
            new Uri("/converted-probe/5/g1" + ConvertedQuery, UriKind.Relative));

        Assert.Equal("converted-probe/{user-id:int}/{group-id?}", GetTemplate(app, "/ConvertedProbe"));
        Assert.Equal("5|g1|mobile|1|9|name|t", body);
    }

    [Fact]
    public async Task ControllersOption_DoesNotAffectRazorPages()
    {
        await using var app = await StartAsync(o => o.Route.Controllers.PreserveExplicitBindingNames = true);

        var body = await app.GetTestClient().GetStringAsync(
            new Uri("/controllers-only-probe/5/g1" + ConvertedQuery, UriKind.Relative));

        Assert.Equal("controllers-only-probe/{user-id:int}/{group-id?}", GetTemplate(app, "/ControllersOnlyProbe"));
        Assert.Equal("5|g1|mobile|1|9|name|t", body);
    }
}
