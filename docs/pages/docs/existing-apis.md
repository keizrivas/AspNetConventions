# Existing & Legacy APIs

**AspNetConventions** is built for "one line and done" on new projects. On an API that already has clients, the same defaults can change your public contract: URLs, query string keys, response bodies, error bodies and JSON handling.

This guide covers what changes, how to keep each part of the contract as it is, and how to adopt the conventions one piece at a time.

---

## What Changes by Default {#what-changes-by-default}

Every feature is **enabled by default**. Before you add the library to an API with existing clients, check how each one affects them:

| Feature | What clients see | Breaks existing clients? |
|---|---|---|
| [Route Standardization](./route-standardization.md) | Route segments and parameters are renamed: `/api/UserProfile/GetById/{userId}` → `/api/user-profile/get-by-id/{user-id}` | **Yes**, for any URL that isn't already kebab-case |
| [Parameter Binding](./route-standardization/parameter-binding.md) | Query string and form keys are renamed too: `?orderId=5` → `?order-id=5` | **Yes**. The old key no longer binds |
| [Response Formatting](./response-formatting.md) | Successful responses are wrapped in an envelope with `data`, `metadata` and `pagination` | **Yes**, for clients that read the body |
| [Exception Handling](./exception-handling.md) | Unhandled exceptions and error results (such as `BadRequest(ModelState)`) use the library's error format instead of `ProblemDetails` or your own | **Yes**, for clients that parse errors |
| [JSON Serialization](./json-serialization.md) | Enums are written as strings, property names are matched case-sensitively, and numbers in quotes are rejected | **Possibly**. See [Keeping Existing JSON Behavior](#keeping-existing-json-behavior) |

::: callout warning title:"<u>Route changes affect your outgoing URLs too</u>"
URLs generated with `Url.Action`, `LinkGenerator`, `CreatedAtAction` and tag helpers follow the new routes. `Location` headers, HATEOAS links and links stored by clients will point to the new URLs.
:::

---

## Start With Everything Off {#start-with-everything-off}

The safest way to add the library to an existing API is to install it with every feature disabled, deploy, and then turn on one feature at a time:

```csharp "Program.cs"
builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        options.Route.IsEnabled = false;
        options.Response.IsEnabled = false;
        options.ExceptionHandling.IsEnabled = false;
        options.Json.IsEnabled = false; // keeps your existing AddJsonOptions(...) settings
    });
```

For Minimal APIs, the same switches are available on [`AddMinimalApiConventions()`](./getting-started.md#addminimalapiconventions). Endpoints that are not mapped on a [`WithAspNetConventions()`](./getting-started.md#withaspnetconventions) group are not affected by routes, response formatting or exception handling at all, so existing Minimal APIs keep working while you add new groups.

With everything off, the API behaves exactly as before. From here, each section below shows how to enable a feature without changing what existing clients see.

---

## Keeping Existing Routes {#keeping-existing-routes}

### Excluding Legacy Endpoints {#excluding-legacy-endpoints}

Keep route standardization on for new code and exclude the endpoints your clients already call:

::: tabs

== tab "MVC Controllers"

```csharp "Program.cs"
// Exclude by controller name (without the "Controller" suffix)
options.Route.Controllers.ExcludeControllers.Add("Orders");
options.Route.Controllers.ExcludeControllers.Add("Customers");

// Or exclude a whole area
options.Route.Controllers.ExcludeAreas.Add("Legacy");
```

== tab "Minimal APIs"

```csharp "Program.cs"
builder.Services.AddMinimalApiConventions();

var app = builder.Build();

// Legacy endpoints: plain group, no conventions applied
var legacy = app.MapGroup("api/v1");
legacy.MapGet("/GetOrder/{orderId}", GetOrder); // → /api/v1/GetOrder/{orderId}

// New endpoints: conventions applied
var api = app.MapGroup("api/v2").WithAspNetConventions();
api.MapGet("/Orders/{orderId}", GetOrder); // → /api/v2/orders/{order-id}
```

Inside a convention group, you can also exclude single routes with [`ExcludeRoutePatterns`](./route-standardization/configuration.md#minimalapirouteoptions) or [`ExcludeTags`](./route-standardization/configuration.md#minimalapirouteoptions).

== tab "Razor Pages"

```csharp "Program.cs"
options.Route.RazorPages.ExcludeFolders.Add("Legacy");
options.Route.RazorPages.ExcludePages.Add("Checkout");
```

:::

### Query String and Form Keys {#query-string-and-form-keys}

Route standardization also renames the keys that **query string** and **form** parameters bind from. A client that sends the old key gets a default value, not an error:

```csharp "OrdersController.cs"
[HttpGet]
public IActionResult Search([FromQuery] int customerId) => Ok(customerId);
```
```
GET /api/orders?customer-id=42   → customerId = 42
GET /api/orders?customerId=42    → customerId = 0   (old key no longer binds)
```

To keep a specific key as clients send it, give it an explicit name and enable [`PreserveExplicitBindingNames`](./route-standardization/parameter-binding.md#preserving-explicit-names):

```csharp "Program.cs"
options.Route.Controllers.PreserveExplicitBindingNames = true;
```
```csharp "OrdersController.cs"
[HttpGet]
public IActionResult Search([FromQuery(Name = "customerId")] int customerId) => Ok(customerId);
// GET /api/orders?customerId=42 → customerId = 42
```

To keep **all** parameter names as they are, set `TransformParameterNames` to `false`. Route segments are still transformed:

```csharp "Program.cs"
options.Route.Controllers.TransformParameterNames = false;
// [HttpGet("GetByUser/{userId}")] → get-by-user/{userId}, and ?customerId= keeps binding
```

For Minimal APIs in a convention group, set [`TransformParameterNames`](./route-standardization/parameter-binding.md#query-string-parameters-minimal-apis) to `false` to keep the query string keys:

```csharp "Program.cs"
options.Route.MinimalApi.TransformParameterNames = false;
// (int customerId) => ... keeps binding from ?customerId=
```

::: callout info title:"<u>Already kebab-case?</u>"
If your existing routes and keys are already lowercase kebab-case, the transformation produces the same URLs and nothing changes for clients. Use the [`AfterRouteTransform`](#verify-before-you-ship) hook to confirm.
:::

---

## Keeping Existing Response Bodies {#keeping-existing-response-bodies}

Response formatting wraps every successful `ObjectResult` in an envelope. To enable it for new endpoints only, skip wrapping for the legacy ones with the [`ShouldWrapResponseAsync`](./response-formatting/configuration.md#responseformattinghooks) hook:

```csharp "Program.cs"
options.Response.Hooks.ShouldWrapResponseAsync = (apiResult, request) =>
{
    // Legacy v1 clients keep the raw response body
    var isLegacy = request.Path?.StartsWith("/api/v1", StringComparison.OrdinalIgnoreCase) == true;
    return Task.FromResult(!isLegacy);
};
```

For Minimal APIs, response formatting is configured per group, so a legacy group can turn it off:

```csharp "Program.cs"
var v1 = app.MapGroup("api/v1").WithAspNetConventions(options =>
{
    options.Response.IsEnabled = false; // routes standardized, bodies unchanged
});
```

::: callout warning title:"<u>Don't wrap what's already wrapped</u>"
If your existing actions already return their own envelope (for example `{ success, data }`), enabling response formatting nests one envelope inside the other. Skip those endpoints with the hook, or teach a [custom response builder](./response-formatting/custom-response-builders.md) to recognize your type through `IsWrappedResponse`. See [Double-Wrapped Responses](./troubleshooting.md#double-wrapped-responses).
:::

---

## Keeping Existing Error Responses {#keeping-existing-error-responses}

If clients parse your current error bodies (`ProblemDetails`, or a custom format written by `UseExceptionHandler` or your own middleware), keep exception handling off, or limit it to new endpoints with the [`ShouldHandleAsync`](./exception-handling/configuration.md#shouldhandleasync) hook. Exceptions it skips propagate to your existing middleware as before:

```csharp "Program.cs"
options.ExceptionHandling.Hooks.ShouldHandleAsync = (exception, request) =>
{
    var isLegacy = request.Path?.StartsWith("/api/v1", StringComparison.OrdinalIgnoreCase) == true;
    return Task.FromResult(!isLegacy);
};
```

To leave specific exceptions or status codes to your existing middleware everywhere, exclude them:

```csharp "Program.cs"
// Your middleware already handles these
options.ExceptionHandling.ExcludeException.Add(typeof(DomainException));
options.ExceptionHandling.ExcludeStatusCodes.Add(HttpStatusCode.Unauthorized);
```

See [Conflict with Other Exception Middleware](./troubleshooting.md#conflict-with-other-exception-middleware) if both handlers write a response.

---

## Keeping Existing JSON Behavior {#keeping-existing-json-behavior}

When `options.Json` is enabled, **AspNetConventions** applies its own serializer settings to MVC (or, with `AddMinimalApiConventions()`, to every Minimal API endpoint). Three defaults differ from the ASP.NET Core web defaults most existing APIs rely on:

| Setting | ASP.NET Core default | AspNetConventions default | Effect on existing clients |
|---|---|---|---|
| Property name matching | Case-insensitive | Case-sensitive ([`CaseInsensitive`](./json-serialization/configuration.md#jsonserializationoptions) = `false`) | A body sent as `{ "UserName": "..." }` no longer binds to `userName` and the property gets its default value |
| Numbers in strings | Allowed (`"42"` reads as `42`) | Rejected ([`NumberHandling`](./json-serialization/configuration.md#numberhandling) = `Strict`) | Requests with quoted numbers fail with `400 Bad Request` |
| Enums | Written as numbers (`2`) | Written as strings (`"Shipped"`) ([`UseStringEnumConverter`](./json-serialization/configuration.md#jsonserializationoptions) = `true`) | Clients expecting numbers read the wrong type |

To keep the ASP.NET Core behavior and still use the library's JSON features (type rules, property ignores, ordering), set them back:

```csharp "Program.cs"
options.Json.CaseInsensitive = true;
options.Json.NumberHandling = NumberHandling.AllowReadingFromString;
options.Json.UseStringEnumConverter = false;
```

If you configure JSON with `AddJsonOptions(...)` today, either move those settings into `options.Json` (use [`ConfigureAdapter`](./json-serialization/configuration.md#configureadapter) for anything not exposed there), or set `options.Json.IsEnabled = false` to keep them untouched.

::: callout info title:"<u>Minimal API JSON is application-wide</u>"
JSON settings from `AddMinimalApiConventions()` apply to **every** Minimal API endpoint, including endpoints outside convention groups. Plain legacy groups are not affected by routes, responses or exception handling, but they are affected by JSON. See [MVC vs Minimal APIs](./json-serialization.md#mvc-vs-minimal-apis).
:::

---

## Incremental Adoption by Version {#incremental-adoption-by-version}

A common path is to leave the current version frozen and apply the conventions to the next one. With MVC, put the legacy controllers in an area (or list them by name) and match their path in the hooks:

```csharp "Program.cs"
static bool IsLegacy(RequestDescriptor request) =>
    request.Path?.StartsWith("/api/v1", StringComparison.OrdinalIgnoreCase) == true;

builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        // Routes: v1 controllers live in the "V1" area
        options.Route.Controllers.ExcludeAreas.Add("V1");

        // Response bodies: unchanged for v1
        options.Response.Hooks.ShouldWrapResponseAsync =
            (result, request) => Task.FromResult(!IsLegacy(request));

        // Error bodies: v1 keeps its existing error handling
        options.ExceptionHandling.Hooks.ShouldHandleAsync =
            (exception, request) => Task.FromResult(!IsLegacy(request));

        // JSON: same behavior as before for every version
        options.Json.CaseInsensitive = true;
        options.Json.NumberHandling = NumberHandling.AllowReadingFromString;
        options.Json.UseStringEnumConverter = false;
    });
```

With Minimal APIs, each version is its own group, so no hooks are needed: map v1 on a plain group and v2 on a `WithAspNetConventions()` group, as shown in [Excluding Legacy Endpoints](#excluding-legacy-endpoints).

---

## Verify Before You Ship {#verify-before-you-ship}

Route changes happen once at startup, so you can see every one of them before any client does. Log them with the [`AfterRouteTransform`](./route-standardization/configuration.md#routeconventionhooks) hook:

```csharp "Program.cs"
options.Route.Hooks.AfterRouteTransform = (route, originalRoute, model) =>
{
    if (!string.Equals(route, originalRoute, StringComparison.Ordinal))
    {
        Console.WriteLine($"[{model.Identity.Kind}] {originalRoute} → {route}");
    }
};
```

Before rolling out, also:

- **Compare OpenAPI documents.** Export your OpenAPI document before and after enabling each feature and diff them. Renamed paths, parameters and schemas show up directly.
- **Run contract tests** against the old URLs, query keys and request bodies your clients send.
- **Check generated links**: `Location` headers from `CreatedAtAction`/`CreatedAtRoute`, and any links you return in response bodies.
- **Enable one feature per release**, so a client problem points to a single change.

---

## Related Documentation {#related-documentation}

* [Route Standardization Configuration](./route-standardization/configuration.md)

* [Response Formatting Configuration](./response-formatting/configuration.md)

* [Exception Handling Configuration](./exception-handling/configuration.md)

* [JSON Serialization Configuration](./json-serialization/configuration.md)

* [Troubleshooting](./troubleshooting.md)
