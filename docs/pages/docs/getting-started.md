# Overview

**AspNetConventions** is designed to be a "plug-and-play" solution that integrates seamlessly into the standard ASP.NET Core. By using these extension methods, you activate automatic route transformation, standardized response formatting, and global exception handling across your entire application.

## Supported Endpoint Types {#supported-endpoint-types}
The library provides consistent standardization across all primary ASP.NET Core endpoint styles:

| Endpoint Type | Supported |
|---|---|
| MVC Controllers | <svg color="#56ce8a" xmlns="http://www.w3.org/2000/svg" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" class="lucide lucide-circle-check-icon lucide-circle-check"><circle cx="12" cy="12" r="10"/><path d="m9 12 2 2 4-4"/></svg> |
| Minimal APIs | <svg color="#56ce8a" xmlns="http://www.w3.org/2000/svg" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" class="lucide lucide-circle-check-icon lucide-circle-check"><circle cx="12" cy="12" r="10"/><path d="m9 12 2 2 4-4"/></svg> |
| Razor Pages | <svg color="#56ce8a" xmlns="http://www.w3.org/2000/svg" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" class="lucide lucide-circle-check-icon lucide-circle-check"><circle cx="12" cy="12" r="10"/><path d="m9 12 2 2 4-4"/></svg> |

## Extension methods {#extension-methods}

### AddAspNetConventions {#addaspnetconventions}
This method enables conventions for MVC Controllers and Razor Pages. It attaches to the `IMvcBuilder` to inject global filters and configuration logic.

```csharp
IMvcBuilder AddAspNetConventions(
    this IMvcBuilder builder,
    Action<AspNetConventionOptions>? configure = null)
```

| Parameter | type | Description |
|---|---|---|
| configure | `Action<AspNetConventionsOptions>?` | An optional action to configure conventions via [AspNetConventionsOptions](./configuration-reference.md#aspnetconventionoptions) object. |

---

### AddMinimalApiConventions {#addminimalapiconventions}
This method enables conventions for Minimal APIs. Call it on the `IServiceCollection` **before** `builder.Build()`. It registers the services Minimal API groups rely on and holds the Minimal API settings.

```csharp
IServiceCollection AddMinimalApiConventions(
    this IServiceCollection services,
    Action<AspNetConventionOptions>? configure = null)
```

| Parameter | Type | Description |
|---|---|---|
| `configure` | `Action<AspNetConventionsOptions>?` | An optional action to configure the Minimal API settings via [AspNetConventionsOptions](./configuration-reference.md#aspnetconventionoptions). |

The options configured here have two roles:

- **JSON (`options.Json`) is application-wide.** ASP.NET Core uses one set of JSON options for every Minimal API endpoint, so JSON is configured here and nowhere else. See [MVC vs Minimal APIs](./json-serialization.md#mvc-vs-minimal-apis).
- **Everything else is a default.** Routes, responses and exception handling configured here are the starting point of every [`WithAspNetConventions()`](#withaspnetconventions) group, which can override them.

It also makes API descriptions, and the OpenAPI documents built from them (Swashbuckle, `Microsoft.AspNetCore.OpenApi`, NSwag, and UIs such as Swagger UI or Scalar), report renamed route parameters under their new names, and lets URL generation (`LinkGenerator`, `Results.CreatedAtRoute`) accept the original parameter names. Calling it more than once is safe; every `configure` action is applied.

MVC is configured separately by [`AddAspNetConventions()`](#addaspnetconventions) and keeps its own settings, JSON included.

---

### WithAspNetConventions {#withaspnetconventions}
This method applies the conventions to the Minimal API endpoints of a route group. Create the group with `MapGroup` and map your endpoints on it, so that route transformation, response formatting and exception handling are applied to them.

```csharp
RouteGroupBuilder WithAspNetConventions(
    this RouteGroupBuilder group,
    Action<IMinimalApiGroupOptions>? configure = null)
```

| Parameter | Type | Description |
|---|---|---|
| `group` | `RouteGroupBuilder` | The route group, for example `app.MapGroup("api")`. Use `app.MapGroup("")` for endpoints without a prefix. |
| `configure` | `Action<IMinimalApiGroupOptions>?` | An optional action to override the [`AddMinimalApiConventions()`](#addminimalapiconventions) settings for this group. It receives a copy of them, with `Route`, `Response` and `ExceptionHandling`. |

**Usage:**
```csharp
builder.Services.AddMinimalApiConventions();

var app = builder.Build();

var api = app.MapGroup("api").WithAspNetConventions();

api.MapGet("/users", GetUsers);
api.MapPost("/users", CreateUser);

app.Run();
```

Each group has its own routes, response envelope and exception handling, and nested groups work too (`app.MapGroup("api").MapGroup("v2").WithAspNetConventions()`). `IMinimalApiGroupOptions` has no `Json` property: JSON is application-wide for Minimal APIs and is configured only in `AddMinimalApiConventions()`. Calling `WithAspNetConventions()` without `AddMinimalApiConventions()` throws an `InvalidOperationException` at startup.

Exceptions thrown while an endpoint of the group runs (parameter binding, filters, the handler and its result) are written as error responses built from the group's options. Exceptions from middleware and from endpoints outside convention groups are not handled.

## Zero Configuration {#zero-configuration}
**AspNetConventions** is designed with a "sensible defaults" philosophy. You can automatically achieve consistent standardization across your entire project without writing a single line of configuration code.

### The Power of One Line {#the-power-of-one-line}

Turn complex setup into a zero-effort implementation. This is all you need to do:

```csharp
// All conventions applied with default settings
builder.Services.AddControllers().AddAspNetConventions();
```

See [AspNetConventionsOptions](./configuration-reference.md#aspnetconventionoptions) for more info about default settings.
