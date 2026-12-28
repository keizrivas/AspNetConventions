# Configuration Reference

Configuration for **AspNetConventions** is centralized through the options callback. Depending on your project type, you can access these settings via the [`.AddAspNetConventions()`](./getting-started.md#addaspnetconventions) method on `IMvcBuilder`, or, for Minimal APIs, the [`AddMinimalApiConventions()`](./getting-started.md#addminimalapiconventions) and [`.WithAspNetConventions()`](./getting-started.md#withaspnetconventions) methods.

## Entry Points {#entry-points}

For **MVC Controllers** and **Razor Pages**:
```csharp "Program.cs"
builder.Services
    .AddControllersWithViews()
    .AddAspNetConventions(options =>
    {
        // Custom options for MVC and Razor Pages here...
    });
```
For **Minimal APIs**:
```csharp "Program.cs"
builder.Services.AddMinimalApiConventions(options =>
{
    // Convention options for Minimal APIs here...
});

var app = builder.Build();

var api = app.MapGroup("api").WithAspNetConventions(options =>
{
    // Overrides for this group here...
});
```
## MVC vs Minimal APIs {#mvc-vs-minimal-apis}

**AspNetConventions** uses **different configuration contexts** depending on the type of endpoint you are working with. This separation exists because each endpoint type is integrated at a different stage of the ASP.NET pipeline.

**Key Difference:**
Each method receives its **own instance of** [`AspNetConventionOptions`](#aspnetconventionoptions), meaning configurations are **not shared automatically** between MVC and Minimal APIs.

This allows you to configure each endpoint type independently.

Several `WithAspNetConventions()` groups can each have their own routes, response envelope and exception handling, starting from the `AddMinimalApiConventions()` settings. JSON is the exception: every Minimal API endpoint shares one set of JSON options, so `options.Json` is configured only in `AddMinimalApiConventions()`. See [MVC vs Minimal APIs](./json-serialization.md#mvc-vs-minimal-apis).

---
**Example:**
```csharp "Program.cs"
builder.Services
    .AddControllersWithViews()
    .AddAspNetConventions(options =>
    {
        // Applies only to MVC Controllers / Razor Pages
        options.Json.CaseStyle = CasingStyle.SnakeCase;
    });

builder.Services.AddMinimalApiConventions(options =>
{
    // Applies only to Minimal APIs
    options.Json.CaseStyle = CasingStyle.CamelCase;
});

var app = builder.Build();

var api = app.MapGroup("api").WithAspNetConventions();
```
---

## AspNetConventionOptions {#aspnetconventionoptions}

**Namespace:** `AspNetConventions.Configuration.Options`

The `AspNetConventionOptions` object is the root configuration container. Every feature within the library is managed through the properties of this class.

| Property | Type | Default | Description |
|---|---|---|---|
| `Route` | [`RouteConventionOptions`](./route-standardization/configuration.md#routeconventionoptions) | `new()` | Route naming convention settings |
| `Response` | [`ResponseFormattingOptions`](./response-formatting/configuration.md#responseformattingoptions) | `new()` | Response formatting settings |
| `Json` | [`JsonSerializationOptions`](./json-serialization/configuration.md#jsonserializationoptions) | `new()` | JSON serialization settings |
| `ExceptionHandling` | [`ExceptionHandlingOptions`](./exception-handling/configuration.md#exceptionhandlingoptions) | `new()` | Exception handling settings |

**Configuration Example:**
You can configure multiple features simultaneously to ensure your API remains consistent across all layers.

```csharp "Program.cs"
builder.Services
    .AddControllers()
    .AddAspNetConventions(options =>
    {
        // Disable response metadata
        options.Response.IncludeMetadata = false;

        // Enforce "snake_case" for JSON properties and Route segments
        options.Json.CaseStyle = CasingStyle.SnakeCase;
        options.Route.CaseStyle = CasingStyle.SnakeCase;

        // Map an exception to a status code
        options.ExceptionHandling.Map<OrderNotFoundException>(HttpStatusCode.NotFound, "ORDER_NOT_FOUND");

        // Register a mapper class for advanced cases
        options.ExceptionHandling.Mappers.Add(new BusinessExceptionMapper());
    });
```

---

## Related Documentation {#related-documentation}

To see the specific properties available for each feature, refer to their individual reference pages:

*   [Route Convention Options](./route-standardization/configuration.md)
    
*   [Response Formatting Options](./response-formatting/configuration.md)
    
*   [JSON Serialization Options](./json-serialization/configuration.md)
    
*   [Exception Handling Options](./exception-handling/configuration.md)