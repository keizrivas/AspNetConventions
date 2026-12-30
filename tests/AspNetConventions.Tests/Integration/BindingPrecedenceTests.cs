using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using AspNetConventions.Routing.Providers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// The query string must not override form and route values, as in ASP.NET Core.
/// </summary>
public class BindingPrecedenceTests
{
    private static Task<WebApplication> StartAsync(Action<AspNetConventionOptions>? configure = null)
        => StartHostAsync(mvc => mvc.AddAspNetConventions(options =>
        {
            options.Route.CaseStyle = CasingStyle.KebabCase;
            configure?.Invoke(options);
        }));

    /// <summary>
    /// Starts an application with the controllers and pages of this project, without conventions by default.
    /// </summary>
    private static Task<WebApplication> StartHostAsync(Action<IMvcBuilder>? configure = null)
        => TestApp.StartAsync(
            builder =>
            {
                var mvc = builder.Services
                    .AddRazorPages()
                    .AddApplicationPart(typeof(TestApp).Assembly)
                    .ConfigureApplicationPartManager(manager =>
                        manager.ApplicationParts.Add(new CompiledRazorAssemblyPart(typeof(TestApp).Assembly)));
                configure?.Invoke(mvc);
            },
            app =>
            {
                app.MapControllers();
                app.MapRazorPages();
            });

    private static void DisableAll(AspNetConventionOptions options)
    {
        options.Route.IsEnabled = false;
        options.Response.IsEnabled = false;
        options.Json.IsEnabled = false;
        options.ExceptionHandling.IsEnabled = false;
    }

    private static async Task<string> SendAsync(WebApplication app, string method, string url, string? form)
    {
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(url, UriKind.Relative));
        if (form != null)
        {
            request.Content = new StringContent(form, System.Text.Encoding.UTF8, "application/x-www-form-urlencoded");
        }

        using var response = await client.SendAsync(request);
        return $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}";
    }

    [Theory]
    [InlineData("GET", "/precedence-probe/show/5?user-id=9", null, "5")]
    [InlineData("GET", "/precedence-probe/show/5?userId=9", null, "5")]
    [InlineData("GET", "/precedence-probe/route-model/5?user-id=9&user-name=q", null, "5|q|")]
    [InlineData("POST", "/precedence-probe/save?user-name=q", "user-name=f", "f")]
    [InlineData("POST", "/precedence-probe/form-model?user-name=q&home-address.street-name=q", "user-name=f&home-address.street-name=f", "0|f|f")]
    [InlineData("POST", "/precedence-probe/form-model?probe-model.user-name=q", "probe-model.user-name=f", "0|f|")]
    public async Task Controllers_FormAndRouteWinOverQuery(string method, string url, string? form, string expected)
    {
        await using var app = await StartAsync();

        Assert.Equal($"200 {expected}", await SendAsync(app, method, url, form));
    }

    [Theory]
    [InlineData("GET", "/probe-precedence/5/7?user-id=9&item-id=9&sort-by=q", null, "5|7|q")]
    [InlineData("POST", "/probe-precedence/5/7?user-id=9&user-name=q&nick-name=q", "user-name=f&nick-name=f", "5|f|f|5|f|")]
    [InlineData("POST", "/probe-precedence/5/7?form.user-name=q&form.home-address.street-name=q", "form.user-name=f&form.home-address.street-name=f", "5|||0|f|f")]
    [InlineData("POST", "/probe-precedence/5/7?handler=Model&user-form.user-name=q", "user-form.user-name=f", "0|f|")]
    public async Task RazorPages_FormAndRouteWinOverQuery(string method, string url, string? form, string expected)
    {
        await using var app = await StartAsync();

        Assert.Equal($"200 {expected}", await SendAsync(app, method, url, form));
    }

    [Theory]
    [InlineData("GET", "/precedence-probe/from-route/5?user-id=9", null, "5")]
    [InlineData("GET", "/precedence-probe/from-route?user-id=9", null, "")]
    [InlineData("GET", "/precedence-probe/from-query/5?user-id=9", null, "9")]
    [InlineData("GET", "/precedence-probe/from-query/5", null, "")]
    [InlineData("POST", "/precedence-probe/from-form?user-name=q", "user-name=f", "f")]
    [InlineData("POST", "/precedence-probe/from-form?user-name=q", "other=f", "")]
    [InlineData("POST", "/precedence-probe/from-form-model?user-id=9&user-name=q", "user-name=f", "0|f|")]
    [InlineData("POST", "/probe-precedence/5/7?handler=Explicit&item-id=9&nick-name=q&sort-by=q", "nick-name=f&sort-by=f", "7|f|q")]
    [InlineData("POST", "/probe-precedence/5/7?handler=Explicit&nick-name=q", "sort-by=f", "7||")]
    public async Task ExplicitSource_OnlyBindsFromThatSource(string method, string url, string? form, string expected)
    {
        await using var app = await StartAsync();

        Assert.Equal($"200 {expected}", await SendAsync(app, method, url, form));
    }

    [Theory]
    [InlineData("/precedence-probe/search?user-id=9&user-name=q&home-address.street-name=q&sort-by=q", "9|q|q|q")]
    [InlineData("/precedence-probe/search?probe-model.user-id=9&probe-model.home-address.street-name=q&sort-by=q", "9||q|q")]
    [InlineData("/precedence-probe/from-query-model?user-id=9&user-name=q&home-address.street-name=q", "9|q|q")]
    [InlineData("/precedence-probe/from-query-model?probeModel.user-id=9&probeModel.home-address.street-name=q", "9||q")]
    [InlineData("/probe-precedence/5/7?sort-by=q", "5|7|q")]
    public async Task QueryString_StillBinds(string url, string expected)
    {
        await using var app = await StartAsync();

        Assert.Equal($"200 {expected}", await SendAsync(app, "GET", url, form: null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RouteWinsOverQuery_WhenNamesAreNotTransformed(bool routeEnabled)
    {
        await using var app = await StartAsync(o =>
        {
            o.Route.IsEnabled = routeEnabled;
            o.Route.Controllers.TransformParameterNames = false;
        });

        var url = routeEnabled ? "/precedence-probe/show/5?user-id=9" : "/PrecedenceProbe/Show/5?user-id=9";
        Assert.Equal("200 5", await SendAsync(app, "GET", url, form: null));
    }

    [Theory]
    [InlineData("GET", "/PrecedenceProbe/Show/5?user-id=9&userId=8", null)]
    [InlineData("GET", "/PrecedenceProbe/RouteModel/5?user-id=9&userId=8&user-name=q", null)]
    [InlineData("GET", "/PrecedenceProbe/Search?userId=9&userName=q&homeAddress.streetName=q&sortBy=q", null)]
    [InlineData("GET", "/PrecedenceProbe/Search?user-id=9&user-name=q&home-address.street-name=q&sort-by=q", null)]
    [InlineData("GET", "/PrecedenceProbe/FromRoute?user-id=9&userId=8", null)]
    [InlineData("GET", "/PrecedenceProbe/FromQuery/5?user-id=9", null)]
    [InlineData("GET", "/PrecedenceProbe/FromQuery/5?userId=9", null)]
    [InlineData("POST", "/PrecedenceProbe/Save?user-name=q&userName=q", "userName=f")]
    [InlineData("POST", "/PrecedenceProbe/Save?user-name=q", "other=f")]
    [InlineData("POST", "/PrecedenceProbe/FormModel?user-name=q&home-address.street-name=q", "UserName=f&HomeAddress.StreetName=f")]
    [InlineData("POST", "/PrecedenceProbe/FormModel?user-name=q", "UserName[]=f&HomeAddress[StreetName]=f")]
    [InlineData("POST", "/PrecedenceProbe/FromForm?user-name=q&userName=q", "other=f")]
    [InlineData("GET", "/ProbePrecedence/5/7?user-id=9&item-id=9&userId=8&itemId=8&sort-by=q", null)]
    [InlineData("POST", "/ProbePrecedence/5/7?user-name=q&nick-name=q&form.user-name=q", "UserName=f&nickName=f&Form.UserName=f")]
    [InlineData("POST", "/ProbePrecedence/5/7?handler=Explicit&item-id=9&nick-name=q&sort-by=q", "other=f")]
    public async Task AllFeaturesDisabled_BindsLikePlainAspNetCore(string method, string url, string? form)
    {
        await using var plain = await StartHostAsync();
        await using var disabled = await StartAsync(DisableAll);

        var expected = await SendAsync(plain, method, url, form);

        Assert.StartsWith("200 ", expected, StringComparison.Ordinal);
        Assert.Equal(expected, await SendAsync(disabled, method, url, form));
    }

    [Fact]
    public async Task Factory_RunsAfterTheAspNetCoreFactories()
    {
        await using var app = await StartAsync();

        var factories = app.Services.GetRequiredService<IOptions<MvcOptions>>().Value.ValueProviderFactories;
        var index = factories.IndexOf(factories.Single(f => f is QueryValueProviderFactory));

        Assert.True(index > factories.IndexOf(factories.Single(f => f is FormValueProviderFactory)));
        Assert.True(index > factories.IndexOf(factories.Single(f => f is RouteValueProviderFactory)));
        Assert.True(index > factories.IndexOf(factories.Single(f => f is JQueryFormValueProviderFactory)));
    }
}
