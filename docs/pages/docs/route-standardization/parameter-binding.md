# Parameter Binding

How **AspNetConventions** handles parameter transformation and model binding across different binding sources.

---

## Basic Parameter Binding {#basic-parameter-binding}

Parameter names are transformed in the URL, but **model binding always uses the original name**. **AspNetConventions** registers internal binding aliases, making the resolution transparent.

```csharp "OrdersController.cs"
// Route: GET /api/orders/get-by-user/{user-id}
[HttpGet("GetByUser/{userId}")]
public ActionResult GetByUser(int userId)   // binds from {user-id}
{
    return Ok(userId);
}
```

### Supported Binding Sources {#supported-binding-sources}

| Attribute | Binding Source | Example |
|-----------|---------------|---------|
| `[FromRoute]` | Route values | `/orders/{order-id}` |
| `[FromQuery]` | Query string | `/orders?order-id=123` |
| `[FromHeader]` | HTTP headers | `X-Order-Id: 123` |
| `[FromForm]` | Form values | `form-data; name="order-id"` |
| `[FromBody]` | Request body | JSON property names |

**Example with multiple binding sources:**

```csharp "AccountsController.cs"
// Route: POST /api/accounts/create/{tenant-id}?referral-code=
[HttpPost("{tenantId}")]
public ActionResult Create(
    [FromRoute] Guid tenantId,      // binds from {tenant-id}
    [FromQuery] string? referralCode, // binds from ?referral-code=
    [FromBody] UserDto request)      // binds from JSON body
{
    return Ok(request);
}
```

### Route Constraints {#route-constraints}

Constraints survive transformation — only the parameter name is rewritten:

```
{UserId:int}       →  {user-id:int}
{Slug:regex(...)}  →  {slug:regex(...)}
{Id:guid}          →  {id:guid}
```

---

## Complex Types {#complex-types}

When you bind a complex type (a class with multiple properties), **AspNetConventions** transforms **all property names recursively** to match your configured case style.

### How It Works {#how-it-works}

1. **Property Discovery** — Scans all public properties of the complex type
2. **Recursive Transformation** — Nested objects have their properties transformed as well
3. **Binding Alias Registration** — Internal aliases map transformed names back to original property names
4. **Transparent Resolution** — Your C# code continues using original property names

### Example Model {#example-model}

```csharp
public class ProductSearchRequest
{
    public string CategoryName { get; set; }      // → category-name
    public string ProductCode { get; set; }       // → product-code
    public PriceRange PriceFilter { get; set; }   // → price-filter (nested)
}

public class PriceRange
{
    public decimal MinPrice { get; set; }         // → min-price
    public decimal MaxPrice { get; set; }         // → max-price
}
```

### Generating URLs {#generating-urls}
With the same call, links to the endpoint can use the original parameter name. `LinkGenerator.GetPathByName("GetUserAccount", new { userId = 42 })` and `Results.CreatedAtRoute("GetUserAccount", new { userId = 42 })` both produce `/user-account/42`. The renames are taken from the target endpoint itself, so each route group's own casing style is used.

### Binding Source Examples {#binding-source-examples}

::: tabs

== tab "[FromQuery]"

Query string parameters use dot notation for nested properties:

```csharp
[HttpGet("[action]")]
public ActionResult Search([FromQuery] ProductSearchRequest request)
{
    return Ok(request);
}
```

**Request URL:**
```
GET /search?category-name=Electronics&product-code=SKU123&price-filter.min-price=10&price-filter.max-price=100
```

**Parsed Object:**
```csharp
// request.CategoryName = "Electronics"
// request.ProductCode = "SKU123"
// request.PriceFilter.MinPrice = 10
// request.PriceFilter.MaxPrice = 100
```

== tab "[FromBody]"

JSON body properties are serialized using the configured case style:

```csharp
[HttpPost("[action]")]
public ActionResult Create([FromBody] ProductSearchRequest request)
{
    return Ok(request);
}
```

**Request Body:**
```json
{
  "category-name": "Electronics",
  "product-code": "SKU123",
  "price-filter": {
    "min-price": 10,
    "max-price": 100
  }
}
```

== tab "[FromForm]"

Form data uses dot notation, same as query strings:

```csharp
[HttpPost("[action]")]
public ActionResult Submit([FromForm] ProductSearchRequest request)
{
    return Ok(request);
}
```

**Request (multipart/form-data):**
```http
POST /submit HTTP/1.1
Content-Type: multipart/form-data; boundary=----FormBoundary

------FormBoundary
Content-Disposition: form-data; name="category-name"

Electronics
------FormBoundary
Content-Disposition: form-data; name="price-filter.min-price"

10
------FormBoundary--
```

== tab "[FromRoute]"

Complex types can bind from route values when the template includes matching placeholders:

```csharp
[HttpGet("[action]/{CategoryName}/{ProductCode}")]
public ActionResult GetProduct([FromRoute] ProductIdentifier product)
{
    return Ok(product);
}

public class ProductIdentifier
{
    public string CategoryName { get; set; }
    public string ProductCode { get; set; }
}
```

**Route template becomes:**
```
/get-product/{category-name}/{product-code}
```

== tab "[FromHeader]"

::: callout warning title:"ASP.NET Core Limitation"
ASP.NET Core does **not** support complex type binding with `[FromHeader]` by default. When you use `[FromHeader]` with a complex type, ASP.NET expects a single header value in a comma-separated format, not individual headers per property.
:::

**For individual header binding**, use separate parameters instead:

```csharp
[HttpGet("[action]")]
public ActionResult GetWithHeaders(
    [FromHeader(Name = "X-Client-Version")] string clientVersion,
    [FromHeader(Name = "X-Request-Id")] string requestId)
{
    return Ok(new { clientVersion, requestId });
}
```

**Request Headers:**
```http
GET /get-with-headers HTTP/1.1
x-client-version: 1.0.0
x-request-id: abc-123
```

:::

---

## Custom Binding Names {#custom-binding-names}

Some binding attributes allow you to explicitly define the parameter name via `IModelNameProvider`. When an explicit name is provided, **AspNetConventions** transforms it according to your configured casing style. The exception is `[FromHeader(Name = "...")]`, which is always kept as written because header names are defined by the client.

```csharp "ProfileController.cs"
// Route: /api/profile/theme-generator/{accent-color}
[HttpGet("[action]/{AccentColor}")]
public ActionResult ThemeGenerator([FromRoute(Name = "AccentColor")] string color)
{
    return Ok(color);
}
```

### Preserving Explicit Names {#preserving-explicit-names}

#### MVC {#preserve-explicit-binding-names-mvc}

By default, a name you set explicitly in a binding attribute is transformed like any other: `[FromRoute(Name = "user_id")]` binds from `{user-id}`. That is a problem when the name is part of a contract you can't change, such as a published API, a webhook payload, or an existing client that already sends `user_id`.

Enable [`PreserveExplicitBindingNames`](./configuration.md#routeconventionoptions) to keep those names exactly as written. It applies to any attribute that sets a `Name`, such as `[FromRoute]`, `[FromQuery]`, `[FromForm]` and `[ModelBinder]`:

```csharp "Program.cs"

builder.Services
    .AddControllersWithViews()
    .AddAspNetConventions(options =>
    {
        // MVC Controllers
        options.Route.Controllers.PreserveExplicitBindingNames = true;

        // Razor Pages
        options.Route.RazorPages.PreserveExplicitBindingNames = true;
    });
```

```csharp "UsersController.cs"
// Route: /get-user/{user_id}?sort_by=&page-size=
[HttpGet("GetUser/{user_id}")]
public ActionResult GetUser(
    [FromRoute(Name = "user_id")] int userId,        // explicit: binds from {user_id}
    [FromQuery(Name = "sort_by")] string? sortBy,    // explicit: binds from ?sort_by=
    [FromQuery] int pageSize)                        // no explicit name: binds from ?page-size=
{
    return Ok(new { userId, sortBy, pageSize });
}
```

Only the explicit names are preserved. The rest of the route (`GetUser` → `get-user`) and parameters without an explicit name (`pageSize` → `page-size`) still follow your configured casing style:

| Declaration | Default | With `PreserveExplicitBindingNames` |
|---|---|---|
| `[FromRoute(Name = "user_id")] int userId` | `{user-id}` | `{user_id}` |
| `[FromQuery(Name = "sort_by")] string? sortBy` | `?sort-by=` | `?sort_by=` |
| `[FromQuery] int pageSize` | `?page-size=` | `?page-size=` |

For route parameters, the explicit name must match the placeholder in the route template (`{user_id}` above), as ASP.NET Core requires.

#### Razor Pages {#preserve-explicit-binding-names-razor-pages}

`options.Route.RazorPages.PreserveExplicitBindingNames` does the same for page model properties, handler parameters, and the matching parameters in the `@page` route:

```csharp "Pages/Edit.cshtml.cs"
public class EditModel : PageModel
{
    [BindProperty(SupportsGet = true, Name = "user_id")]
    public int UserId { get; set; }        // explicit: binds from {user_id}

    [BindProperty(Name = "source_device")]
    public string? Source { get; set; }    // explicit: binds from form field "source_device"

    [BindProperty]
    public string? UserName { get; set; }  // no explicit name: binds from form field "user-name"
}
```

```html "Pages/Edit.cshtml"
@page "{user_id}"
<!-- Route becomes: /edit/{user_id} -->
@model EditModel

<form method="post">
    <input asp-for="Source" />    <!-- Generates name="source_device" -->
    <input asp-for="UserName" />  <!-- Generates name="user-name" -->
</form>
```

Route parameters are preserved only for pages compiled at build time, which is the default. With Razor runtime compilation and no build-time compilation, they are still transformed and won't match the preserved name.

::: callout info title:"A complex type has one set of names"
The property names of a complex type, and of the types nested in it, are the same everywhere in the application. Use the same settings for every page and controller that binds the type: if one is excluded and another isn't, the names are transformed for both.
:::

#### Minimal APIs {#preserve-explicit-binding-names-minimal-apis}
Enable [`PreserveExplicitBindingNames`](./configuration.md#minimalapirouteoptions) to keep the original name of any parameter bound with an explicit `[FromRoute(Name = "...")]` or `[FromQuery(Name = "...")]` (including properties of `[AsParameters]` types):

```csharp
var api = app.MapGroup("").WithAspNetConventions(options => {
    options.Route.MinimalApi.PreserveExplicitBindingNames = true;
});

// GET user-account/{user_id} (parameter not transformed)
api.MapGet("/UserAccount/{user_id}", ([FromRoute(Name = "user_id")] int userId) => Results.Ok(new { ... }));
```

### Complex Objects with Custom Names {#complex-objects-with-custom-names}

There are two levels of customization:

1. **Parameter-level prefix** — Using `[FromQuery(Name = "...")]` on the action parameter
2. **Property-level names** — Using `[ModelBinder(Name = "...")]` on class properties

**Both levels are transformed:**

```csharp "ProductsController.cs"
public class ProductFilter
{
    public string CategoryName { get; set; }
    public decimal MinPrice { get; set; }
}

[HttpGet("[action]")]
public ActionResult Search([FromQuery(Name = "FilterBy")] ProductFilter filter)
{
    return Ok(filter);
}
```

**Before:**
```
/search?FilterBy.CategoryName=Electronics&FilterBy.MinPrice=10
```

**After:**
```
/search?filter-by.category-name=Electronics&filter-by.min-price=10
```

### Property-Level Custom Names {#property-level-custom-names}

Override individual property names using `[ModelBinder(Name = "...")]`:

```csharp "ProductsController.cs"
public class SearchFilters
{
    [ModelBinder(Name = "Category")]
    public string CategoryName { get; set; }    // "Category" → "category"

    [ModelBinder(Name = "Q")]
    public string SearchQuery { get; set; }     // "Q" → "q"

    public PriceRange Prices { get; set; }      // "Prices" → "prices"
}

public class PriceRange
{
    [ModelBinder(Name = "From")]
    public decimal Min { get; set; }            // "From" → "from"

    [ModelBinder(Name = "To")]
    public decimal Max { get; set; }            // "To" → "to"
}

[HttpGet("[action]")]
public ActionResult Search([FromQuery(Name = "F")] SearchFilters filters)
{
    return Ok(filters);
}
```

**Result (kebab-case):**
```
/search?f.category=Electronics&f.q=laptop&f.prices.from=100&f.prices.to=500
```

When [`PreserveExplicitBindingNames`](./configuration.md#routeconventionoptions) is enabled, only properties **without** explicit `[ModelBinder(Name = "...")]` are transformed.

---

## Minimal APIs Parameter Binding {#minimal-apis-parameter-binding}

Minimal API route parameters are transformed by default ([`TransformParameterNames`](./configuration.md#minimalapirouteoptions)), and handler parameters keep their original names. ASP.NET Core generates a Minimal API handler's binding code from the original route template, so **AspNetConventions** also exposes every renamed route value under its original name when the endpoint runs:

```csharp "Program.cs"
builder.Services.AddMinimalApiConventions();

var app = builder.Build();
var api = app.MapGroup("").WithAspNetConventions();

// Route: GET /orders/{order-id}
api.MapGet("/Orders/{orderId}", (int orderId) => Results.Ok(orderId)) // binds from {order-id}
   .WithName("GetOrder");
```

The value can also be read by its transformed name, for example `HttpContext.Request.RouteValues["order-id"]`.

| Scenario | Name to use | Example |
|---|---|---|
| Handler parameter | Original | `(int orderId)` |
| `[FromRoute(Name = "...")]` and `[AsParameters]` properties | Original | `[FromRoute(Name = "orderId")]` |
| Reading route values | Either | `RouteValues["order-id"]` or `RouteValues["orderId"]` |
| Generating URLs | Either | `Results.CreatedAtRoute("GetOrder", new { orderId = 42 })` → `/orders/42` |
| OpenAPI document | Transformed | path parameter `order-id` |

::: callout info title:"Middleware sees only the transformed name"
The original-name values are added when the endpoint starts running, so endpoint handlers and endpoint filters see both names. Middleware that runs after routing but before the endpoint (authorization policies, rate limiting, custom middleware) sees only the transformed name, for example `RouteValues["order-id"]`.
:::

### Query String Parameters {#query-string-parameters-minimal-apis}

Minimal API query string parameters are transformed by default ([`TransformParameterNames`](./configuration.md#minimalapirouteoptions)), so they bind from the configured casing style, as in MVC controllers:

```csharp "Program.cs"
// GET /products?page=2&page-size=10
api.MapGet("/products", (int page = 1, int pageSize = 20) => Results.Ok(new { page, pageSize }));
```

| Parameter | Binds from |
|---|---|
| `int pageSize` | `?page-size=` |
| `[FromQuery(Name = "sortBy")] string? sort` | `?sort-by=`, or `?sortBy=` with `PreserveExplicitBindingNames = true` |
| Properties of an `[AsParameters]` type | `?page-size=` for `PageSize` |

OpenAPI documents, [pagination links](../response-formatting/metadata.md#how-link-generation-works) and generated URLs use the new names too. The `ShouldTransformParameter` hook and the excluded routes and tags also apply to query string parameters.

::: callout warning title:"The old key no longer binds"
Clients that send `?pageSize=10` get the default value, or a `400` response if the parameter is required. To keep the names written in the handlers, turn the option off for every group or for one. It also keeps the route parameter names:

```csharp
options.Route.MinimalApi.TransformParameterNames = false;
```

A nested group with its own `WithAspNetConventions()` decides the names of its route and query string parameters; the rest of the path follows the outer group. If two parameters would bind from the same key, for example `[FromQuery(Name = "page-size")]` and `int pageSize`, the second one keeps its name.
:::

::: callout warning title:"Code that runs before the endpoint sees the key the client sent"
Update the query string names used by middleware and policies. For example, an output cache policy with `SetVaryByQuery("pageSize")` must use `"page-size"`; otherwise every page size shares one cached response.
:::

### OpenAPI, Swagger UI and Scalar {#openapi-swagger-ui-and-scalar-minimal-apis}
The generated OpenAPI document describes `user-id` as a path parameter, so Swagger UI and Scalar send `/user-account/42`. ASP.NET Core alone would describe the handler parameter `userId` as a query string parameter, and those tools would send `/user-account/{user-id}?userId=42`. The services that correct this are registered by [`AddMinimalApiConventions()`](../getting-started.md#addminimalapiconventions) , which [`WithAspNetConventions()`](../getting-started.md#withaspnetconventions) requires.


### Explicit binding names {#explicit-binding-names-minimal-apis}
`[FromRoute(Name = "...")]` must use the **original** parameter name from the route template. ASP.NET Core validates the name against the original template at startup, so the transformed name (`"user-id"`) throws `InvalidOperationException: 'user-id' is not a route parameter.`

```csharp
api.MapGet("/UserAccount/{userId}", ([FromRoute(Name = "userId")] int id) => Results.Ok(new { id }));
```


---

## Razor Pages Property Binding {#razor-pages-property-binding}

In Razor Pages, [`TransformPropertyNames`](./configuration.md#razorpagesrouteoptions) (enabled by default) transforms `[BindProperty]` names automatically, creating a seamless experience between standardized routes and your page models.

### Basic Property Binding {#basic-property-binding}
```csharp "Pages/Edit.cshtml.cs"
public class EditModel : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int UserId { get; set; }   // bound from {user-id}

    [BindProperty(SupportsGet = true, Name = "SourceDevice")]
    public string? Source { get; set; } // bound from {source-device}

    [BindProperty]
    public string UserName { get; set; }   // bound from form field (POST) "user-name"
}
```

```html "Pages/Edit.cshtml"
@page "{UserId}"
<!-- Route becomes: /edit/{user-id}?source-device= -->
@model EditModel

<h1>Edit User</h1>

<form method="post">
    <input asp-for="UserName" />  <!-- Generates name="user-name" -->
    <button type="submit">Save</button>
</form>
...
```

### How Property Binding Works {#how-property-binding-works}

The transformation applies to three binding scenarios:

| Binding Source | Original Name | Transformed Name | Example |
|----------------|---------------|------------------|---------|
| **Route Values** | `UserId` | `user-id` | `/edit/123` → `UserId = 123` |
| **Query Strings** | `SourceDevice` | `source-device` | `?source-device=mobile` → `Source = "mobile"` |
| **Form Fields** | `UserName` | `user-name` | `<input name="user-name">` → `UserName = "value"` |


### Property Binding With Razor View {#property-binding-with-razor-view}

**AspNetConventions** extends ASP.NET Core's built-in **Tag Helpers** to automatically transform `asp-for` attribute outputs into your configured casing style. The form fields always match your standardized route conventions without any extra code in your views.

**Example:**

```csharp
// Your page model
[BindProperty]
public string UserName { get; set; }
```

```html
<!-- Your Razor view (no changes needed) -->
<input asp-for="UserName" />
```
Generated HTML with **AspNetConventions**:
```html
<input name="user-name" id="UserName" />
```
This seamless integration means you never have to manually maintain HTML attribute names, see how to [Enable Tag Helpers](../getting-started/quick-start.md#enable-tag-helpers) in your setup.