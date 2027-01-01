# Collection Result Adapters

An [adapter](./configuration.md#icollectionresultadapter) teaches **AspNetConventions** to read a collection type it does not know, such as the paged list returned by your data access library. Endpoints return that type as-is: the items go directly in `data`, and the response gets the same `pagination` block as [`ApiResults.Paginate()`](./api-results.md#pagination-methods).

---

## When to Use an Adapter {#when-to-use-an-adapter}

| Situation | Use |
| --- | --- |
| Many endpoints return the same paged type from a library or a shared layer | An adapter, registered once |
| You want endpoints to keep returning that type, without mapping it each time | An adapter, registered once |
| A few endpoints, or you already have the items and the total count as separate values | [`ApiResults.Paginate()`](./api-results.md#pagination-methods) |

Both can be used in the same application. Adapters are not called for `ApiResults.Paginate()` or [`CollectionResult<T>`](./metadata.md#collectionresult).

---

## Example: X.PagedList (Entity Framework) {#collection-result-adapter-example}

This example uses `IPagedList<T>` from the [X.PagedList.EF](https://www.nuget.org/packages/X.PagedList.EF) package. The same steps apply to any other paged type.

```bash
dotnet add package X.PagedList.EF
```

**1. The service returns the library's type.** `ToPagedListAsync` runs the EF Core query and returns one page together with the total count:

```csharp "ProductService.cs"
using Microsoft.EntityFrameworkCore;
using X.PagedList;
using X.PagedList.EF;

public interface IProductService
{
    Task<IPagedList<Product>> GetPagedAsync(int page, int pageSize);
}

public sealed class ProductService(AppDbContext db) : IProductService
{
    public Task<IPagedList<Product>> GetPagedAsync(int page, int pageSize) =>
        db.Products
            .AsNoTracking()
            .OrderBy(product => product.Id)
            .ToPagedListAsync(page, pageSize);
}
```

**2. The adapter converts that type.** It implements [`ICollectionResultAdapter`](./configuration.md#icollectionresultadapter): `CanHandle` selects the values to convert, and `Convert` maps them to a [`CollectionResult<T>`](./metadata.md#collectionresult):

```csharp "PagedListAdapter.cs"
using System.Collections;
using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Http.Models;
using X.PagedList;

public sealed class PagedListAdapter : ICollectionResultAdapter
{
    public bool CanHandle(object data) => data is IPagedList and IEnumerable;

    public ICollectionResult Convert(object data)
    {
        var page = (IPagedList)data;

        return new CollectionResult<object>(
            items: ((IEnumerable)data).Cast<object>(),
            totalRecords: page.TotalItemCount,
            pageNumber: page.PageNumber,
            pageSize: page.PageSize);
    }
}
```

**3. Register the adapter.** `IPagedList` is the non-generic interface of every `IPagedList<T>`, so one registration covers all item types. The first adapter whose `CanHandle` returns `true` is used, and a value that no adapter handles is wrapped as usual:

```csharp "Program.cs"
using AspNetConventions;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Use your own database provider and connection string
builder.Services.AddDbContext<AppDbContext>(options => ...);

builder.Services.AddScoped<IProductService, ProductService>();

builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        options.Response.CollectionResultAdapters.Add(new PagedListAdapter());
    });

var app = builder.Build();

app.MapControllers();
app.Run();
```

**4. Return the service result from the endpoint.** No mapping is needed:

```csharp "ProductsController.cs"
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(IProductService products) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetProducts(int page = 1, int pageSize = 20)
    {
        return Ok(await products.GetPagedAsync(page, pageSize));
    }
}
```

**Response** to `GET /api/products?page=2&page-size=2` (`metadata` omitted):

```json
{
  "status": "success",
  "statusCode": 200,
  "message": null,
  "data": [
    { "id": 3, "name": "Product 3" },
    { "id": 4, "name": "Product 4" }
  ],
  "pagination": {
    "pageNumber": 2,
    "pageSize": 2,
    "totalPages": 30,
    "totalRecords": 60,
    "links": {
      "firstPageUrl": "https://example.com/api/products?page=1&page-size=2",
      "lastPageUrl": "https://example.com/api/products?page=30&page-size=2",
      "nextPageUrl": "https://example.com/api/products?page=3&page-size=2",
      "previousPageUrl": "https://example.com/api/products?page=1&page-size=2"
    }
  }
}
```

---

## Minimal APIs {#collection-result-adapters-minimal-apis}

Register the adapter in `AddMinimalApiConventions()` for every group, or in `WithAspNetConventions()` for one group only. Return the value with `Results.Ok()`, because a value returned directly from a Minimal API handler is not wrapped:

```csharp
var api = app.MapGroup("api").WithAspNetConventions(options =>
{
    options.Response.CollectionResultAdapters.Add(new PagedListAdapter());
});

api.MapGet("products", async (
    IProductService products,
    int page = 1,
    int pageSize = 20) =>
        Results.Ok(await products.GetPagedAsync(page, pageSize)));
```

This endpoint is called with `GET /api/products?page=2&page-size=2`, as in MVC. See [Query String Parameters](../route-standardization/parameter-binding.md#query-string-parameters-minimal-apis).

---

## Page Number and Size {#page-number-and-size}

Each value is resolved separately, in this order:

1. The `PageNumber` or `PageSize` of the adapter's result, when it is not `null`
2. The query string, using the key that the endpoint binds
3. The default: page `1`, and [`Pagination.DefaultPageSize`](./configuration.md#paginationoptions)

The adapter above sets both values, so the `pagination` block always matches the page that was read. If your paged type only has the items and the total count, leave them out and set the default page size:

```csharp
// In the adapter: page number and size come from the query string or the defaults
return new CollectionResult<T>(page.Items, page.TotalCount);

// In Program.cs: same default as the pageSize parameter of the action (default: 25)
options.Response.Pagination.DefaultPageSize = 20;
```

::: callout warning title:"Match the default page size"
When the adapter does not set `PageSize`, set `Pagination.DefaultPageSize` to the same default as the library that pages the data. Otherwise `totalPages` and the links are wrong when the client does not send a page size. For example, 60 records paged by 20 make 3 pages, but a `DefaultPageSize` of 10 reports 6.
:::
