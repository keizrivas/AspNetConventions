using System.Net;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for controller routes and model binding.
/// </summary>
public class MvcBindingTests
{
    private static Task<WebApplication> StartAsync(Action<AspNetConventionOptions>? configure = null)
        => TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(options =>
            {
                options.Route.CaseStyle = CasingStyle.KebabCase;
                configure?.Invoke(options);
            }),
            app => app.MapControllers());

    private static Task<WebApplication> StartViewsAsync(Action<AspNetConventionOptions>? configure = null)
        => TestApp.StartAsync(
            builder => builder.Services
                .AddControllersWithViews()
                .AddApplicationPart(typeof(TestApp).Assembly)
                .ConfigureApplicationPartManager(manager =>
                    manager.ApplicationParts.Add(new CompiledRazorAssemblyPart(typeof(TestApp).Assembly)))
                .AddAspNetConventions(options =>
                {
                    options.Route.CaseStyle = CasingStyle.KebabCase;
                    configure?.Invoke(options);
                }),
            app => app.MapControllers());

    private static string? GetTemplate(WebApplication app, string action)
        => ((Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)app).DataSources
            .SelectMany(d => d.Endpoints)
            .OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .First(e => e.DisplayName!.Contains(action, StringComparison.Ordinal))
            .RoutePattern.RawText;

    [Fact]
    public async Task ControllersDisabled_KeepsRoutesAndNames()
    {
        await using var app = await StartAsync(o => o.Route.Controllers.IsEnabled = false);

        Assert.Equal("BindingProbe/{tenantId}/Items/Get/{itemId:int}", GetTemplate(app, "BindingProbeController.Get"));
        Assert.Equal("t|5", await app.GetAsync("/BindingProbe/t/Items/Get/5"));
        Assert.Equal("c", await app.PostAsync("/PropertyProbe/Search", ("SearchFilter.CategoryName", "c")));
    }

    [Fact]
    public async Task ControllerRouteParameter_IsTransformedAndBound()
    {
        await using var app = await StartAsync();

        Assert.Equal("binding-probe/{tenant-id}/items/get/{item-id:int}", GetTemplate(app, ".BindingProbeController.Get"));
        Assert.Equal("t|5", await app.GetAsync("/binding-probe/t/items/get/5"));
        Assert.Equal("t|", await app.GetAsync("/binding-probe/t/items"));
        Assert.Equal("t|5", await app.GetAsync("/binding-probe/t/items/one/5"));
        Assert.Equal("t|5", await app.GetAsync("/binding-probe/t/items/two/5"));
    }

    [Fact]
    public async Task ControllerRouteParameter_Binds_WhenNamesAreNotTransformed()
    {
        await using var app = await StartAsync(o => o.Route.Controllers.TransformParameterNames = false);

        Assert.Equal("t|5", await app.GetAsync("/binding-probe/t/items/get/5"));
        Assert.Equal("5|7", await app.GetAsync("/property-probe/show/5/7"));
    }

    [Fact]
    public async Task ControllerRouteParameter_Binds_WhenTheHookSkipsItForOneAction()
    {
        await using var app = await StartAsync(o => o.Route.Hooks.ShouldTransformParameter = context =>
            !(context.ParameterName == "tenantId" && context.RouteModelContext.Action?.ActionName == "Get"));

        Assert.Equal("t|5", await app.GetAsync("/binding-probe/t/items/get/5"));
        Assert.Equal("t|", await app.GetAsync("/binding-probe/t/items"));
    }

    [Fact]
    public async Task ActionWithoutItsOwnRoute_TransformsQueryNames()
    {
        await using var app = await StartAsync();

        Assert.Equal("t|name", await app.GetAsync("/binding-probe/t/items?sort-by=name"));
        Assert.Equal("t|", await app.GetAsync("/binding-probe/t/items?sortBy=name"));
    }

    [Theory]
    [InlineData("/body-probe")]
    [InlineData("/body-probe/named")]
    public async Task BodyParameter_KeepsValidationErrorKeys(string url)
    {
        await using var app = await StartAsync(o => o.Response.IsEnabled = false);
        using var client = app.GetTestClient();
        using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync(new Uri(url, UriKind.Relative), content);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Title", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("new-item", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ConventionalRoute_KeepsBinding()
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(o => o.Route.CaseStyle = CasingStyle.KebabCase),
            app => app.MapControllerRoute("items", "conventional/{itemId}", new { controller = "ConventionalProbe", action = "Show" }));

        Assert.Equal("5|name", await app.GetAsync("/conventional/5?sort-by=name"));
        Assert.Equal("5|name", await app.GetAsync("/conventional/5?sortBy=name"));
    }

    [Theory]
    [InlineData(false, "source-device")]
    [InlineData(true, "source_device")]
    public async Task ViewForm_BindsTheRenderedNames(bool preserve, string explicitName)
    {
        await using var app = await StartViewsAsync(o => o.Route.Controllers.PreserveExplicitBindingNames = preserve);

        var html = await app.GetAsync("/view-probe/edit");

        Assert.Contains("name=\"home-address.street-name\"", html, StringComparison.Ordinal);
        Assert.Contains($"name=\"{explicitName}\"", html, StringComparison.Ordinal);
        Assert.Equal("u|s|p|d", await app.SubmitAsync("/view-probe/edit", "u", "s", "p", "d"));
        Assert.Equal("u|||", await app.PostAsync("/view-probe/edit", ("edit-form.user-name", "u")));
    }

    [Fact]
    public async Task ViewForm_WithControllersDisabled_KeepsOriginalNames()
    {
        await using var app = await StartViewsAsync(o => o.Route.Controllers.IsEnabled = false);

        Assert.Contains("name=\"UserName\"", await app.GetAsync("/ViewProbe/Edit"), StringComparison.Ordinal);
        Assert.Equal("u|s|p|", await app.PostAsync(
            "/ViewProbe/Edit", ("UserName", "u"), ("HomeAddress.StreetName", "s"), ("OrderLines[0].ProductName", "p")));
    }

    [Fact]
    public async Task ViewListForm_BindsTheRenderedNames()
    {
        await using var app = await StartViewsAsync();

        Assert.Equal("p", await app.SubmitAsync("/view-probe/list", "p"));
    }

    [Theory]
    [InlineData(false, "{tenant-id}")]
    [InlineData(true, "{tenant_id}")]
    public async Task ControllerRouteParameter_WithExplicitName_Binds(bool preserve, string expected)
    {
        await using var app = await StartAsync(o => o.Route.Controllers.PreserveExplicitBindingNames = preserve);

        Assert.Equal($"explicit-binding-probe/{expected}/get", GetTemplate(app, "ExplicitBindingProbeController.Get"));
        Assert.Equal("t", await app.GetAsync("/explicit-binding-probe/t/get"));
    }

    [Theory]
    [InlineData(false, "{group-id:int}")]
    [InlineData(true, "{group_id:int}")]
    public async Task ControllerProperties_BindFromTheRoute(bool preserve, string expected)
    {
        await using var app = await StartAsync(o => o.Route.Controllers.PreserveExplicitBindingNames = preserve);

        Assert.Equal($"property-probe/show/{{user-id:int}}/{expected}", GetTemplate(app, "PropertyProbeController.Show"));
        Assert.Equal("5|7", await app.GetAsync("/property-probe/show/5/7"));
    }

    [Theory]
    [InlineData("search-filter.category-name")]
    [InlineData("category-name")]
    public async Task ComplexControllerProperty_BindsFromTheForm(string field)
    {
        await using var app = await StartAsync();

        Assert.Equal("c", await app.PostAsync("/property-probe/search", (field, "c")));
    }

    [Theory]
    [InlineData("probe-form.title")]
    [InlineData("title")]
    public async Task ComplexActionParameter_BindsWithAndWithoutPrefix(string field)
    {
        await using var app = await StartAsync();

        Assert.Equal("x", await app.PostAsync("/plain-probe/save", (field, "x")));
    }

    [Fact]
    public async Task HostsStartedInParallel_DoNotShareState()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            await using var app = await StartAsync();
            return await app.GetAsync("/binding-probe/t/items/get/5");
        })));

        Assert.All(results, result => Assert.Equal("t|5", result));
    }

    [Fact]
    public async Task ExplicitHeaderName_IsNotTransformed()
    {
        await using var app = await StartAsync(o => o.Route.CaseStyle = CasingStyle.SnakeCase);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Request-Id", "abc");

        Assert.Equal("abc", await client.GetStringAsync(new Uri("/header_probe/show", UriKind.Relative)));
    }

    [Fact]
    public async Task RegexConstraints_AreNotTransformed()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        Assert.Equal("A/B", await app.GetAsync("/constraint-probe/path/A/B"));
        Assert.Equal("ABX", await app.GetAsync("/constraint-probe/codeABX"));

        var response = await client.GetAsync(new Uri("/constraint-probe/codeAX", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
