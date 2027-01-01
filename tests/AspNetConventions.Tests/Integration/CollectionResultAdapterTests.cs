using System.Net;
using System.Text.Json;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for <c>options.Response.CollectionResultAdapters</c>.
/// </summary>
public class CollectionResultAdapterTests
{
    private const string Base = "http://localhost/paged-probe";

    /// <summary>
    /// Starts an app that serves the same endpoints under <c>/paged-probe</c> from MVC or Minimal APIs.
    /// </summary>
    private static Task<WebApplication> StartAsync(
        bool minimalApi,
        Action<ResponseFormattingOptions>? configure = null,
        bool preserveExplicitNames = false,
        bool transformQueryParameters = true)
    {
        return minimalApi
            ? TestApp.StartAsync(
                builder => builder.Services.AddMinimalApiConventions(),
                app => MapEndpoints(app.MapGroup("PagedProbe")
                    .WithAspNetConventions(options =>
                    {
                        options.Route.MinimalApi.PreserveExplicitBindingNames = preserveExplicitNames;
                        options.Route.MinimalApi.TransformQueryParameters = transformQueryParameters;
                        configure?.Invoke(options.Response);
                    })))
            : TestApp.StartAsync(
                builder => builder.AddControllersWithConventions(options =>
                {
                    options.Route.Controllers.PreserveExplicitBindingNames = preserveExplicitNames;
                    configure?.Invoke(options.Response);
                }),
                app => app.MapControllers());
    }

    private static void MapEndpoints(RouteGroupBuilder group)
    {
        group.MapGet("/Items", () => Results.Ok(PagedData.Items()));
        group.MapGet("/Others", () => Results.Ok(PagedData.Others()));
        group.MapGet("/Empty", () => Results.Ok(PagedData.Empty()));
        group.MapGet("/Paginate", () => PagedData.Paginate());
        group.MapGet("/Paged", (int page = 1, int pageSize = 20) => Results.Ok(PagedData.Page(page, pageSize)));
        group.MapGet("/PagedExplicit", (int page = 1, [FromQuery(Name = "page_size")] int size = 20) =>
            Results.Ok(PagedData.Page(page, size)));
        group.MapGet("/PagedModel", ([AsParameters] ExplicitPageRequest request) =>
            Results.Ok(PagedData.Page(request.Page, request.Size)));
        group.MapGet("/Message", () => ApiResults.Ok(PagedData.Items(), "Retrieved."));
    }

    private static async Task<JsonElement> GetAsync(WebApplication app, string path)
    {
        using var client = app.GetTestClient();
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {body}");

        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private static void AssertItemIds(JsonElement root, params int[] expected)
    {
        var ids = root.GetProperty("data").EnumerateArray().Select(item => item.GetProperty("id").GetInt32());
        Assert.Equal(expected, ids.ToArray());
    }

    private static void AssertPagination(
        JsonElement root, int pageNumber, int pageSize, int totalPages, int totalRecords)
    {
        var pagination = root.GetProperty("pagination");

        Assert.Equal(pageNumber, pagination.GetProperty("pageNumber").GetInt32());
        Assert.Equal(pageSize, pagination.GetProperty("pageSize").GetInt32());
        Assert.Equal(totalPages, pagination.GetProperty("totalPages").GetInt32());
        Assert.Equal(totalRecords, pagination.GetProperty("totalRecords").GetInt32());
    }

    private static string? Link(JsonElement root, string name)
    {
        var links = root.GetProperty("pagination").GetProperty("links");
        return links.TryGetProperty(name, out var link) ? link.GetString() : null;
    }

    [Fact]
    public async Task Mvc_StartsWithAnAdapter()
    {
        await using var app = await StartAsync(
            minimalApi: false,
            response => response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>()));

        var root = await GetAsync(app, "/paged-probe/items");

        AssertItemIds(root, 1, 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdaptedCollection_WritesItemsInData_AndPaginationBlock(bool minimalApi)
    {
        await using var app = await StartAsync(minimalApi, response =>
            response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>()));

        var root = await GetAsync(app, "/paged-probe/items?search=foo&page=2&page-size=20");

        AssertItemIds(root, 1, 2);
        AssertPagination(root, pageNumber: 2, pageSize: 20, totalPages: 3, totalRecords: 60);
        Assert.Equal($"{Base}/items?page=1&page-size=20&search=foo", Link(root, "firstPageUrl"));
        Assert.Equal($"{Base}/items?page=3&page-size=20&search=foo", Link(root, "lastPageUrl"));
        Assert.Equal($"{Base}/items?page=3&page-size=20&search=foo", Link(root, "nextPageUrl"));
        Assert.Equal($"{Base}/items?page=1&page-size=20&search=foo", Link(root, "previousPageUrl"));
    }

    [Fact]
    public async Task Mvc_ActionReturningTheCollectionType_IsAdapted()
    {
        await using var app = await StartAsync(
            minimalApi: false,
            response => response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>()));

        var root = await GetAsync(app, "/paged-probe/direct");

        AssertItemIds(root, 1, 2);
        AssertPagination(root, pageNumber: 1, pageSize: 25, totalPages: 3, totalRecords: 60);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdaptedCollection_InsideAnApiResult_KeepsTheMessage(bool minimalApi)
    {
        await using var app = await StartAsync(minimalApi, response =>
            response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>()));

        var root = await GetAsync(app, "/paged-probe/message");

        Assert.Equal("Retrieved.", root.GetProperty("message").GetString());
        AssertItemIds(root, 1, 2);
        AssertPagination(root, pageNumber: 1, pageSize: 25, totalPages: 3, totalRecords: 60);
    }

    [Theory]
    // The adapter's values win over the query string
    [InlineData(false, 3, 10, "?page=2&page-size=20", 3, 10, 6)]
    [InlineData(true, 3, 10, "?page=2&page-size=20", 3, 10, 6)]
    // Each value falls back on its own
    [InlineData(false, 3, null, "?page=2&page-size=20", 3, 20, 3)]
    [InlineData(true, 3, null, "?page=2&page-size=20", 3, 20, 3)]
    [InlineData(false, null, 10, "?page=2&page-size=20", 2, 10, 6)]
    [InlineData(true, null, 10, "?page=2&page-size=20", 2, 10, 6)]
    // Query string
    [InlineData(false, null, null, "?page=2&page-size=20", 2, 20, 3)]
    [InlineData(true, null, null, "?page=2&page-size=20", 2, 20, 3)]
    // Defaults, with DefaultPageSize set to 15 below
    [InlineData(false, null, null, "", 1, 15, 4)]
    [InlineData(true, null, null, "", 1, 15, 4)]
    public async Task PageNumberAndSize_ComeFromAdapter_ThenQuery_ThenDefaults(
        bool minimalApi,
        int? adapterPage,
        int? adapterPageSize,
        string query,
        int expectedPage,
        int expectedPageSize,
        int expectedTotalPages)
    {
        await using var app = await StartAsync(minimalApi, response =>
        {
            response.Pagination.DefaultPageSize = 15;
            response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>(adapterPage, adapterPageSize));
        });

        var root = await GetAsync(app, "/paged-probe/items" + query);

        AssertPagination(root, expectedPage, expectedPageSize, expectedTotalPages, totalRecords: 60);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SeveralAdapters_OnlyTheOneThatCanHandleTheValueIsUsed(bool minimalApi)
    {
        var items = new PagedListAdapter<PagedItem>();
        var others = new PagedListAdapter<OtherPagedItem>();

        await using var app = await StartAsync(minimalApi, response =>
        {
            response.CollectionResultAdapters.Add(items);
            response.CollectionResultAdapters.Add(others);
        });

        var root = await GetAsync(app, "/paged-probe/others");

        Assert.Equal("a", Assert.Single(root.GetProperty("data").EnumerateArray()).GetProperty("code").GetString());
        AssertPagination(root, pageNumber: 1, pageSize: 25, totalPages: 1, totalRecords: 7);
        Assert.Equal(0, items.ConvertCalls);
        Assert.Equal(1, others.ConvertCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TypeNoAdapterHandles_IsWrappedAsUsual(bool minimalApi)
    {
        var adapter = new PagedListAdapter<PagedItem>();
        await using var app = await StartAsync(minimalApi, response =>
            response.CollectionResultAdapters.Add(adapter));

        var root = await GetAsync(app, "/paged-probe/others");

        Assert.Equal(200, root.GetProperty("statusCode").GetInt32());
        Assert.Equal(7, root.GetProperty("data").GetProperty("totalCount").GetInt32());
        Assert.Single(root.GetProperty("data").GetProperty("items").EnumerateArray());
        Assert.False(root.TryGetProperty("pagination", out _));
        Assert.Equal(0, adapter.ConvertCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyCollection_WritesAnEmptyArray_AndZeroTotals(bool minimalApi)
    {
        await using var app = await StartAsync(minimalApi, response =>
            response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>()));

        var root = await GetAsync(app, "/paged-probe/empty");

        Assert.Equal(JsonValueKind.Array, root.GetProperty("data").ValueKind);
        Assert.Empty(root.GetProperty("data").EnumerateArray());
        AssertPagination(root, pageNumber: 1, pageSize: 25, totalPages: 0, totalRecords: 0);
        Assert.Equal($"{Base}/empty?page=1&page-size=25", Link(root, "firstPageUrl"));
        Assert.Equal($"{Base}/empty?page=1&page-size=25", Link(root, "lastPageUrl"));
        Assert.Null(Link(root, "nextPageUrl"));
        Assert.Null(Link(root, "previousPageUrl"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Paginate_StillWorks_WithAdaptersRegistered(bool minimalApi)
    {
        var adapter = new PagedListAdapter<PagedItem>();
        await using var app = await StartAsync(minimalApi, response =>
            response.CollectionResultAdapters.Add(adapter));

        var root = await GetAsync(app, "/paged-probe/paginate");

        AssertItemIds(root, 1, 2);
        AssertPagination(root, pageNumber: 2, pageSize: 4, totalPages: 3, totalRecords: 9);
        Assert.Equal($"{Base}/paginate?page=3&page-size=4", Link(root, "nextPageUrl"));
        Assert.Equal(0, adapter.ConvertCalls);
    }

    [Theory]
    [InlineData(false, "paged", "page-size")]
    [InlineData(false, "paged-explicit", "page-size")]
    [InlineData(false, "paged-explicit", "page_size", true)]
    [InlineData(false, "paged-model", "page-size")]
    [InlineData(true, "paged", "page-size")]
    [InlineData(true, "paged-explicit", "page-size")]
    [InlineData(true, "paged-explicit", "page_size", true)]
    [InlineData(true, "paged-model", "page-size")]
    [InlineData(true, "paged-model", "page_size", true)]
    [InlineData(true, "paged", "pageSize", false, false)]
    [InlineData(true, "paged-explicit", "page_size", false, false)]
    [InlineData(true, "paged-model", "page_size", false, false)]
    public async Task Links_UseThePageSizeKeyTheEndpointBinds(
        bool minimalApi, string path, string key, bool preserveExplicitNames = false, bool transformQueryParameters = true)
    {
        await using var app = await StartAsync(
            minimalApi,
            response => response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>()),
            preserveExplicitNames,
            transformQueryParameters);

        var first = await GetAsync(app, $"/paged-probe/{path}?page=1&{key}=2");

        AssertItemIds(first, 1, 2);
        AssertPagination(first, pageNumber: 1, pageSize: 2, totalPages: 30, totalRecords: 60);
        Assert.Equal($"{Base}/{path}?page=2&{key}=2", Link(first, "nextPageUrl"));

        // Following the link keeps the page size
        var next = await GetAsync(app, new Uri(Link(first, "nextPageUrl")!).PathAndQuery);

        AssertItemIds(next, 3, 4);
        AssertPagination(next, pageNumber: 2, pageSize: 2, totalPages: 30, totalRecords: 60);
    }

    [Theory]
    [InlineData(false, "pageSize", "page-size")]
    [InlineData(true, "pageSize", "page-size")]
    [InlineData(true, "page-size", "pageSize", false)]
    public async Task PageSizeKeyTheEndpointDoesNotBind_IsIgnoredByThePagination(
        bool minimalApi, string sentKey, string boundKey, bool transformQueryParameters = true)
    {
        await using var app = await StartAsync(
            minimalApi,
            response =>
            {
                response.Pagination.DefaultPageSize = 20;
                response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>());
            },
            transformQueryParameters: transformQueryParameters);

        var root = await GetAsync(app, $"/paged-probe/paged?{sentKey}=2");

        Assert.Equal(20, root.GetProperty("data").GetArrayLength());
        AssertPagination(root, pageNumber: 1, pageSize: 20, totalPages: 3, totalRecords: 60);
        Assert.Equal($"{Base}/paged?page=2&{boundKey}=20", Link(root, "nextPageUrl"));
    }

    [Theory]
    [InlineData("page-size")]
    [InlineData("pageSize")]
    public async Task Mvc_WithoutParameterRenaming_ReadsBothKeysLikeTheAction(string key)
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(options =>
            {
                options.Route.Controllers.TransformParameterNames = false;
                options.Response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>());
            }),
            app => app.MapControllers());

        var root = await GetAsync(app, $"/paged-probe/paged?{key}=2");

        AssertItemIds(root, 1, 2);
        AssertPagination(root, pageNumber: 1, pageSize: 2, totalPages: 30, totalRecords: 60);
        Assert.Equal($"{Base}/paged?page=2&pageSize=2", Link(root, "nextPageUrl"));
    }

    [Fact]
    public async Task MinimalApi_AdapterAddedToOneGroup_DoesNotAffectAnotherGroup()
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.Services.AddMinimalApiConventions(),
            app =>
            {
                MapEndpoints(app.MapGroup("with").WithAspNetConventions(options =>
                    options.Response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>())));
                MapEndpoints(app.MapGroup("without").WithAspNetConventions());
            });

        var adapted = await GetAsync(app, "/with/items");
        var wrapped = await GetAsync(app, "/without/items");

        AssertItemIds(adapted, 1, 2);
        AssertPagination(adapted, pageNumber: 1, pageSize: 25, totalPages: 3, totalRecords: 60);

        Assert.Equal(60, wrapped.GetProperty("data").GetProperty("totalCount").GetInt32());
        Assert.False(wrapped.TryGetProperty("pagination", out _));
    }

    [Fact]
    public async Task MinimalApi_AdapterInTheDefaults_AppliesToEveryGroup()
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.Services.AddMinimalApiConventions(options =>
                options.Response.CollectionResultAdapters.Add(new PagedListAdapter<PagedItem>())),
            app =>
            {
                MapEndpoints(app.MapGroup("first").WithAspNetConventions());
                MapEndpoints(app.MapGroup("second").WithAspNetConventions());
            });

        AssertItemIds(await GetAsync(app, "/first/items"), 1, 2);
        AssertItemIds(await GetAsync(app, "/second/items"), 1, 2);
    }
}
