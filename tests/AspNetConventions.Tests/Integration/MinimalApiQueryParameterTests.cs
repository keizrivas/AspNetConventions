using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for the query string parameters renamed by
/// <c>options.Route.MinimalApi.TransformParameterNames</c>.
/// </summary>
public class MinimalApiQueryParameterTests
{
    private static Task<WebApplication> StartAsync(
        Action<RouteGroupBuilder> map,
        Action<IMinimalApiGroupOptions>? configure = null,
        bool transform = true,
        Action<WebApplication>? configureApp = null)
    {
        return TestApp.StartAsync(
            builder =>
            {
                builder.Services.AddEndpointsApiExplorer();
                builder.Services.AddMinimalApiConventions();
            },
            app =>
            {
                configureApp?.Invoke(app);
                map(app.MapGroup("api").WithAspNetConventions(options =>
                {
                    options.Route.MinimalApi.TransformParameterNames = transform;
                    configure?.Invoke(options);
                }));
            });
    }

    private static async Task<string> GetAsync(
        WebApplication app, string path, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var client = app.GetTestClient();
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(expected == response.StatusCode, $"{(int)response.StatusCode}: {body}");
        return body;
    }

    private static async Task<string> GetDataAsync(WebApplication app, string path)
    {
        using var document = JsonDocument.Parse(await GetAsync(app, path));
        return document.RootElement.GetProperty("data").GetRawText();
    }

    [Fact]
    public async Task Disabled_KeepsTheOriginalNames()
    {
        await using var app = await StartAsync(
            api => api.MapGet("/products", (int pageSize = 20) => Results.Ok(pageSize)), transform: false);

        Assert.Equal("2", await GetDataAsync(app, "/api/products?pageSize=2"));
        Assert.Equal("20", await GetDataAsync(app, "/api/products?page-size=2"));
    }

    [Fact]
    public async Task ObsoleteTransformRouteParameters_StillKeepsEveryName()
    {
        await using var app = await StartAsync(
            api => api.MapGet("/orders/{orderId}", (int orderId, int pageSize) => Results.Ok($"{orderId}:{pageSize}")),
#pragma warning disable CS0618 // The old name must keep working
            options => options.Route.MinimalApi.TransformRouteParameters = false);
#pragma warning restore CS0618

        Assert.Equal("\"1:2\"", await GetDataAsync(app, "/api/orders/1?pageSize=2"));
        Assert.Equal(
            "api/orders/{orderId}",
            Assert.Single(app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
                .RoutePattern.RawText?.TrimStart('/'));
    }

    [Theory]
    [InlineData(CasingStyle.KebabCase, "page-size")]
    [InlineData(CasingStyle.SnakeCase, "page_size")]
    public async Task Parameter_BindsFromTheConfiguredCaseStyle_Only(CasingStyle style, string key)
    {
        await using var app = await StartAsync(
            api => api.MapGet("/products", (int pageSize = 20) => Results.Ok(pageSize)),
            options => options.Route.CaseStyle = style);

        Assert.Equal("2", await GetDataAsync(app, $"/api/products?{key}=2"));
        Assert.Equal("2", await GetDataAsync(app, $"/api/products?{key.ToUpperInvariant()}=2"));
        Assert.Equal("20", await GetDataAsync(app, "/api/products?pageSize=2"));
        Assert.Equal("2", await GetDataAsync(app, $"/api/products?pageSize=3&{key}=2"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/ProductList")]
    [InlineData("/products/{productId}/items")]
    public async Task Parameter_Binds_WhetherOrNotTheRouteChanges(string route)
    {
        await using var app = await StartAsync(api =>
            api.MapGet(route, (int pageSize, string? productId = null) => Results.Ok($"{pageSize}:{productId}")));

        var path = route switch
        {
            "/" => "/api/?product-id=a&",
            "/ProductList" => "/api/product-list?product-id=a&",
            _ => "/api/products/a/items?product-id=ignored&",
        };

        Assert.Equal("\"2:a\"", await GetDataAsync(app, path + "page-size=2"));
    }

    [Fact]
    public async Task RequiredParameter_SentWithTheOldName_IsABadRequest()
    {
        await using var app = await StartAsync(api =>
            api.MapGet("/products", (int pageSize) => Results.Ok(pageSize)));

        await GetAsync(app, "/api/products?pageSize=2", HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(false, "page-size")]
    [InlineData(true, "page_Size")]
    public async Task ExplicitName_FollowsPreserveExplicitBindingNames(bool preserve, string key)
    {
        await using var app = await StartAsync(
            api => api.MapGet("/products", ([FromQuery(Name = "page_Size")] int size, int pageNumber) =>
                Results.Ok($"{size}:{pageNumber}")),
            options => options.Route.MinimalApi.PreserveExplicitBindingNames = preserve);

        Assert.Equal("\"2:3\"", await GetDataAsync(app, $"/api/products?{key}=2&page-number=3"));
    }

    [Fact]
    public async Task SupportedTypes_AreBound()
    {
        await using var app = await StartAsync(api =>
        {
            api.MapGet("/types", (int[] productIds, DayOfWeek? weekDay, Sku mainSku, Uri? homePage, HttpContext context,
                CancellationToken cancellationToken) =>
                Results.Ok($"{string.Join(',', productIds)}|{weekDay}|{mainSku.Value}|{homePage}"));
            api.MapGet("/model", ([AsParameters] SearchRequest request) =>
                Results.Ok($"{request.SearchText}|{request.Size}|{request.TenantId}"));
        });

        Assert.Equal(
            "\"1,2|Monday|A1|http://a/\"",
            await GetDataAsync(app, "/api/types?product-ids=1&product-ids=2&week-day=Monday&main-sku=A1&home-page=http://a/"));
        Assert.Equal("\"foo|5|\"", await GetDataAsync(app, "/api/model?search-text=foo&max-size=5&tenant-id=x"));
    }

    [Fact]
    public async Task RequestQuery_KeepsWhatTheClientSent()
    {
        string? afterEndpoint = null;

        await using var app = await StartAsync(
            api => api.MapGet("/products", (int pageSize, HttpRequest request) => Results.Ok(
                $"{pageSize}|{request.Query["page-size"]}|{request.Query["pageSize"]}|{string.Join(',', request.Query.Keys)}|{request.QueryString}")),
            configureApp: app => app.Use(async (context, next) =>
            {
                await next(context);
                afterEndpoint = context.Request.Query["pageSize"];
            }));

        Assert.Equal(
            "\"2|2|2|page-size,pageSize|?page-size=2&pageSize=3\"",
            JsonSerializer.Serialize(JsonSerializer.Deserialize<string>(
                await GetDataAsync(app, "/api/products?page-size=2&pageSize=3")), _relaxed));
        Assert.Equal("3", afterEndpoint);
    }

    private static readonly JsonSerializerOptions _relaxed = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [Fact]
    public async Task ExcludedEndpoints_AndTheHook_KeepTheOriginalName()
    {
        await using var app = await StartAsync(
            api =>
            {
                api.MapGet("/by-pattern", (int pageSize) => Results.Ok(pageSize));
                api.MapGet("/by-tag", (int pageSize) => Results.Ok(pageSize)).WithTags("internal");
                api.MapGet("/by-hook", (int rawSize, int pageSize) => Results.Ok($"{rawSize}:{pageSize}"));
            },
            options =>
            {
                options.Route.MinimalApi.ExcludeRoutePatterns.Add("api/by-pattern");
                options.Route.MinimalApi.ExcludeTags.Add("internal");
                options.Route.Hooks.ShouldTransformParameter = parameter => parameter.ParameterName != "rawSize";
            });

        Assert.Equal("2", await GetDataAsync(app, "/api/by-pattern?pageSize=2"));
        Assert.Equal("2", await GetDataAsync(app, "/api/by-tag?pageSize=2"));
        Assert.Equal("\"1:2\"", await GetDataAsync(app, "/api/by-hook?rawSize=1&page-size=2"));
    }

    [Fact]
    public async Task NestedGroup_UsesItsOwnCaseStyle()
    {
        await using var app = await StartAsync(api =>
        {
            api.MapGet("/outer", (int pageSize) => Results.Ok(pageSize));
            api.MapGroup("nested")
                .WithAspNetConventions(options => options.Route.CaseStyle = CasingStyle.SnakeCase)
                .MapGet("/inner", (int pageSize) => Results.Ok(pageSize));
        });

        Assert.Equal("2", await GetDataAsync(app, "/api/outer?page-size=2"));

        // Not wrapped twice: the inner group already wrote the envelope
        Assert.Contains("\"data\":2", await GetAsync(app, "/api/nested/inner?page_size=2"), StringComparison.Ordinal);
        await GetAsync(app, "/api/nested/inner?page-size=2", HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("option")]
    [InlineData("minimal-api")]
    [InlineData("route")]
    [InlineData("tag")]
    [InlineData("pattern")]
    public async Task NestedGroup_CanKeepTheOriginalNames(string how)
    {
        await using var app = await StartAsync(api => api.MapGroup("legacy")
            .WithAspNetConventions(options =>
            {
                options.Response.IsEnabled = false;
                options.Route.MinimalApi.TransformParameterNames = how != "option";
                options.Route.MinimalApi.IsEnabled = how != "minimal-api";
                options.Route.IsEnabled = how != "route";
                if (how == "tag")
                {
                    options.Route.MinimalApi.ExcludeTags.Add("v1");
                }
                else if (how == "pattern")
                {
                    options.Route.MinimalApi.ExcludeRoutePatterns.Add("*/Orders/*");
                }
            })
            .MapGet("/Orders/{orderId}", (int orderId, int pageSize) => Results.Ok($"{orderId}:{pageSize}"))
            .WithTags("v1")
            .WithName("GetOrder"));

        Assert.Equal("\"1:2\"", await GetDataAsync(app, "/api/legacy/orders/1?pageSize=2"));
        await GetAsync(app, "/api/legacy/orders/1?page-size=2", HttpStatusCode.BadRequest);
        AssertNames(app, "orderId", "pageSize");
    }

    [Theory]
    [InlineData(CasingStyle.KebabCase, CasingStyle.SnakeCase, "user-orders", "order_id", "page_size")]
    [InlineData(CasingStyle.SnakeCase, CasingStyle.KebabCase, "user_orders", "order-id", "page-size")]
    [InlineData(CasingStyle.KebabCase, CasingStyle.KebabCase, "user-orders", "order-id", "page-size")]
    public async Task NestedGroup_DecidesEveryParameterName(
        CasingStyle outer, CasingStyle inner, string segment, string routeName, string queryName)
    {
        await using var app = await StartAsync(
            api => api.MapGroup("nested")
                .WithAspNetConventions(options =>
                {
                    options.Response.IsEnabled = false;
                    options.Route.CaseStyle = inner;
                })
                .MapGet("/UserOrders/{orderId}", (int orderId, int pageSize) => Results.Ok($"{orderId}:{pageSize}"))
                .WithName("GetOrder"),
            options => options.Route.CaseStyle = outer);

        // The path keeps the style of the outer group
        var path = app.Services.GetRequiredService<LinkGenerator>()
            .GetPathByName("GetOrder", new { orderId = 1, pageSize = 2 });

        Assert.Equal($"/api/nested/{segment}/1?{queryName}=2", path);
        Assert.Equal("\"1:2\"", await GetDataAsync(app, path!));
        AssertNames(app, routeName, queryName);
    }

    private static void AssertNames(WebApplication app, string routeName, string queryName)
    {
        var endpoint = Assert.Single(
            app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>());
        Assert.Equal(routeName, Assert.Single(endpoint.RoutePattern.Parameters).Name);

        var description = Assert.Single(app.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items.SelectMany(group => group.Items));
        Assert.Equal(
            [(routeName, BindingSource.Path), (queryName, BindingSource.Query)],
            description.ParameterDescriptions.Select(parameter => (parameter.Name, parameter.Source)));
    }

    [Fact]
    public async Task ParametersWithTheSameTransformedName_StaySeparate()
    {
        await using var app = await StartAsync(api =>
        {
            api.MapGet("/both", ([FromQuery(Name = "page-size")] int? newSize, int? pageSize) =>
                Results.Ok($"{newSize}:{pageSize}"));
            api.MapGet("/both-reversed", (int? pageSize, [FromQuery(Name = "page-size")] int? newSize) =>
                Results.Ok($"{newSize}:{pageSize}"));
            api.MapGet("/similar", (int? pageSize, int? page_size) => Results.Ok($"{pageSize}:{page_size}"));
        });

        Assert.Equal("\"1:2\"", await GetDataAsync(app, "/api/both?page-size=1&pageSize=2"));
        Assert.Equal("\"1:2\"", await GetDataAsync(app, "/api/both-reversed?page-size=1&pageSize=2"));
        Assert.Equal("\"1:3\"", await GetDataAsync(app, "/api/similar?page-size=1&page_size=3"));
    }

    [Fact]
    public async Task OtherGroups_AreNotAffected()
    {
        await using var app = await StartAsync(
            api => api.MapGet("/products", (int pageSize) => Results.Ok(pageSize)),
            configureApp: app => app.MapGroup("other")
                .WithAspNetConventions(options => options.Route.MinimalApi.TransformParameterNames = false)
                .MapGet("/products", (int pageSize) => Results.Ok(pageSize)));

        Assert.Equal("2", await GetDataAsync(app, "/api/products?page-size=2"));
        Assert.Equal("2", await GetDataAsync(app, "/other/products?pageSize=2"));
    }

    [Fact]
    public async Task GeneratedUrls_UseTheNewName()
    {
        await using var app = await StartAsync(api =>
            api.MapGet("/orders/{orderId}", (int orderId, int pageSize) => Results.Ok($"{orderId}:{pageSize}"))
                .WithName("GetOrder"));

        var path = app.Services.GetRequiredService<LinkGenerator>()
            .GetPathByName("GetOrder", new { orderId = 5, pageSize = 10, other = 1 });

        Assert.Equal("\"5:10\"", await GetDataAsync(app, path!));
        Assert.Contains("page-size=10", path, StringComparison.Ordinal);
        Assert.Contains("other=1", path, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "order-id", "page-size")]
    [InlineData(false, "orderId", "pageSize")]
    public async Task ApiDescription_UsesTheBoundName(bool transform, string routeName, string queryName)
    {
        await using var app = await StartAsync(
            api => api.MapGet("/orders/{orderId}", (int orderId, int pageSize, [FromHeader] string? traceId) =>
                Results.Ok(orderId + pageSize)),
            transform: transform);

        var description = Assert.Single(app.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items.SelectMany(group => group.Items));

        Assert.Equal(
            [(routeName, BindingSource.Path), (queryName, BindingSource.Query), ("traceId", BindingSource.Header)],
            description.ParameterDescriptions.Select(parameter => (parameter.Name, parameter.Source)));
    }

    [Theory]
    [InlineData("?page=2&page-size=2&search-text=a")]
    [InlineData("?page=2&pageSize=2")]
    [InlineData("")]
    public async Task Pagination_IsTheSameAsInMvc(string query)
    {
        await using var app = await TestApp.StartAsync(
            builder =>
            {
                builder.AddControllersWithConventions(options => Configure(options.Response));
                builder.Services.AddMinimalApiConventions(options => Configure(options.Response));
            },
            app =>
            {
                app.MapControllers();
                app.MapGroup("minimal").WithAspNetConventions()
                    .MapGet("/paged", (int page = 1, int pageSize = 20) => Results.Ok(PagedData.Page(page, pageSize)));
            });

        var mvc = JsonSerializer.Deserialize<JsonElement>(await GetAsync(app, "/paged-probe/paged" + query));
        var minimal = JsonSerializer.Deserialize<JsonElement>(await GetAsync(app, "/minimal/paged" + query));

        Assert.Equal(
            JsonSerializer.Serialize(mvc).Replace("/paged-probe/", "/minimal/", StringComparison.Ordinal),
            JsonSerializer.Serialize(minimal));
        Assert.Contains("page-size=", JsonSerializer.Serialize(minimal), StringComparison.Ordinal);

        static void Configure(ResponseFormattingOptions response)
        {
            response.IncludeMetadata = false;
            response.Pagination.DefaultPageSize = 20;
            response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>());
        }
    }

    public sealed record SearchRequest(
        string? SearchText,
        [FromQuery(Name = "maxSize")] int Size,
        [FromHeader] string? TenantId);

    public sealed record Sku(string Value)
    {
        public static bool TryParse(string? value, [NotNullWhen(true)] out Sku? result)
        {
            result = value == null ? null : new Sku(value);
            return result != null;
        }
    }
}
