using AspNetConventions.Core.Enums;
using Microsoft.AspNetCore.TestHost;
using Xunit;
using static AspNetConventions.Tests.Integration.RazorPagesTestExtensions;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for Razor Pages model binding.
/// </summary>
public class RazorPagesBindingTests
{
    private static readonly (string, string)[] ConvertedForm =
        [("user-form.user-name", "u"), ("user-form.home-address.street-name", "s"), ("user-form.order-lines[0].product-name", "p")];

    private static readonly (string, string)[] OriginalForm =
        [("userForm.UserName", "u"), ("userForm.HomeAddress.StreetName", "s"), ("userForm.OrderLines[0].ProductName", "p")];

    [Fact]
    public async Task ComplexBindProperty_BindsTheRenderedNames()
    {
        await using var app = await StartPagesAsync();

        Assert.Contains("name=\"form.home-address.street-name\"", await app.GetAsync("/probe-form"), StringComparison.Ordinal);
        Assert.Equal("u|s|p", await app.SubmitAsync("/probe-form", "u", "s", "p"));
    }

    [Fact]
    public async Task ListBindProperty_BindsTheRenderedNames()
    {
        await using var app = await StartPagesAsync();

        Assert.Contains("name=\"order-lines[0].product-name\"", await app.GetAsync("/probe-list"), StringComparison.Ordinal);
        Assert.Equal("p", await app.SubmitAsync("/probe-list", "p"));
        Assert.Equal("p", await app.PostAsync("/probe-list", ("[0].product-name", "p")));
    }

    [Fact]
    public async Task ComplexBindProperty_BindsWithoutPrefix()
    {
        await using var app = await StartPagesAsync();

        Assert.Equal("u|s|", await app.PostAsync("/probe-form", ("user-name", "u"), ("home-address.street-name", "s")));
    }

    [Fact]
    public async Task BindPropertiesAttribute_BindsRouteAndForm()
    {
        await using var app = await StartPagesAsync();

        Assert.Equal("5|u", await app.SubmitAsync("/probe-bind-all/5", "u"));
    }

    [Fact]
    public async Task RazorPagesDisabled_KeepsOriginalNames()
    {
        await using var app = await StartPagesAsync(o => o.Route.RazorPages.IsEnabled = false);

        Assert.Contains("name=\"Form.UserName\"", await app.GetAsync("/ProbeForm"), StringComparison.Ordinal);
        Assert.Equal("u|s|p", await app.SubmitAsync("/ProbeForm", "u", "s", "p"));
        Assert.Equal("u|s|p", await app.PostAsync("/ProbeHandlers?handler=Form", OriginalForm));
    }

    [Fact]
    public async Task ExcludedPage_KeepsOriginalNames()
    {
        await using var app = await StartPagesAsync(o =>
        {
            // Every page that binds the type, or one nested in it: its property names are the same for the whole application
            o.Route.RazorPages.ExcludePages.UnionWith(["ProbeHandlers", "ProbeForm", "Form", "ProbeList"]);
        });

        Assert.Equal("u|s|p", await app.PostAsync("/ProbeHandlers?handler=Form", OriginalForm));
    }

    [Fact]
    public async Task ExcludedFolder_KeepsOriginalNames()
    {
        await using var app = await StartPagesAsync(o =>
        {
            o.Route.RazorPages.ExcludeFolders.Add("ProbeExcluded");
            o.Route.RazorPages.ExcludePages.UnionWith(["ProbeForm", "ProbeHandlers", "ProbeList"]);
        });

        Assert.Contains("name=\"Form.UserName\"", await app.GetAsync("/ProbeExcluded/Form"), StringComparison.Ordinal);
        Assert.Equal("u|s|p", await app.SubmitAsync("/ProbeExcluded/Form", "u", "s", "p"));
    }

    [Fact]
    public async Task SeveralHostsInOneProcess_AllBindComplexTypes()
    {
        await using var first = await StartPagesAsync();
        await using var second = await StartPagesAsync();
        await using var snakeCase = await StartPagesAsync(o => o.Route.CaseStyle = CasingStyle.SnakeCase);

        Assert.Equal("u|s|p", await first.PostAsync("/probe-handlers?handler=Form", ConvertedForm));
        Assert.Equal("u|s|p", await second.PostAsync("/probe-handlers?handler=Form", ConvertedForm));
        Assert.Equal("u|s|p", await first.SubmitAsync("/probe-form", "u", "s", "p"));
        Assert.Equal("u|s|p", await snakeCase.SubmitAsync("/probe_form", "u", "s", "p"));
    }

    [Fact]
    public async Task RouteValues_Bind_ByDefault()
    {
        await using var app = await StartPagesAsync();

        Assert.Equal("5|7", await app.GetAsync("/probe-route/5/7"));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task RouteValues_Bind_WhenOnlyPropertiesOrParametersAreTransformed(bool properties, bool parameters)
    {
        await using var app = await StartPagesAsync(o =>
        {
            o.Route.RazorPages.TransformPropertyNames = properties;
            o.Route.RazorPages.TransformParameterNames = parameters;
        });

        Assert.Equal("5|7", await app.GetAsync("/probe-route/5/7"));
    }

    [Fact]
    public async Task PropertiesNotTransformed_FormBindsTheRenderedNames()
    {
        await using var app = await StartPagesAsync(o =>
        {
            o.Route.RazorPages.TransformPropertyNames = false;
            o.Route.RazorPages.ExcludePages.Add("ProbeHandlers");
        });

        Assert.Contains("name=\"Form.UserName\"", await app.GetAsync("/probe-form"), StringComparison.Ordinal);
        Assert.Equal("u|s|p", await app.SubmitAsync("/probe-form", "u", "s", "p"));
    }

    [Theory]
    [InlineData("UserId")]
    [InlineData("itemId")]
    public async Task RouteValues_Bind_WhenTheHookSkipsAParameter(string skipped)
    {
        await using var app = await StartPagesAsync(o =>
            o.Route.Hooks.ShouldTransformParameter = context => context.ParameterName != skipped);

        Assert.Equal("5|7", await app.GetAsync("/probe-route/5/7"));
    }

    [Fact]
    public async Task RouteValues_Bind_WhenTheTemplateIsTooLong()
    {
        await using var app = await StartPagesAsync(o => o.Route.MaxRouteTemplateLength = 20);

        Assert.Equal("5|7", await app.GetAsync("/ProbeRoute/5/7"));
    }

    [Fact]
    public async Task GenericTypesWithTheSameName_BothBind()
    {
        await using var app = await StartPagesAsync();

        Assert.Equal("1|2", await app.PostAsync(
            "/probe-handlers?handler=Ranges", ("ranges.int-range.min-value", "1"), ("ranges.decimal-range.min-value", "2")));
    }

    [Theory]
    [InlineData(false, "max-price")]
    [InlineData(true, "max_price")]
    public async Task NestedRecords_Bind(bool preserveExplicitNames, string maxName)
    {
        await using var app = await StartPagesAsync(o =>
            o.Route.RazorPages.PreserveExplicitBindingNames = preserveExplicitNames);

        Assert.Equal("i|1|2", await app.PostAsync(
            "/probe-handlers?handler=Record",
            ("product.item-name", "i"),
            ("product.price-range.min-price", "1"),
            ($"product.price-range.{maxName}", "2")));
    }

    [Fact]
    public async Task HandlerParameter_BindsWithAndWithoutPrefix()
    {
        await using var app = await StartPagesAsync();

        Assert.Equal("u|s|p", await app.PostAsync("/probe-handlers?handler=Form", ConvertedForm));
        Assert.Equal("u|s|", await app.PostAsync(
            "/probe-handlers?handler=Form", ("user-name", "u"), ("home-address.street-name", "s")));
    }

    [Theory]
    [InlineData(CasingStyle.SnakeCase, "/probe_handlers")]
    [InlineData(CasingStyle.PascalCase, "/ProbeHandlers")]
    public async Task ExplicitHeaderName_IsNotTransformed(CasingStyle style, string path)
    {
        await using var app = await StartPagesAsync(o => o.Route.CaseStyle = style);
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Request-Id", "abc");

        Assert.Equal("abc", await client.GetStringAsync(new Uri(path + "?handler=Header", UriKind.Relative)));
    }
}
