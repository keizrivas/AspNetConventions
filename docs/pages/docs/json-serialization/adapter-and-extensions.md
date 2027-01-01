# Adapter & Extensions

The casing rules, per-type configuration, and serializer options described in the rest of this guide are translated into the underlying serializer's native format by an **adapter**.

---

## ConfigureAdapter {#configureadapter}

`ConfigureAdapter<TAdapter, TOptions>` selects the active serializer adapter and (optionally) reaches the low-level settings of that serializer that aren't exposed through the standard `options.Json.*` API.

### The default: System.Text.Json {#default-adapter}

Out of the box, **AspNetConventions** uses `SystemTextJsonAdapter`, which is built on `System.Text.Json` (included with .NET — no extra dependency).

You don't need to do anything to opt in. If `ConfigureAdapter` is never called, the framework wires up `SystemTextJsonAdapter` automatically:

```csharp "Program.cs"
builder.Services
    .AddControllers()
    .AddAspNetConventions(options =>
    {
        // SystemTextJsonAdapter is used implicitly
        options.Json.CaseStyle = CasingStyle.SnakeCase;
    });
```

### Newtonsoft.Json {#newtonsoft-json}

If your application depends on Newtonsoft.Json (`Json.NET`), for example on `JObject` payloads, `Json.NET` `JsonConverter` implementations, `[JsonProperty]` attributes or a library that only understands `Json.NET`, use the separate [**AspNetConventions.Mvc.NewtonsoftJson**](../getting-started/quick-start.md#installation-newtonsoft-json) package. It reads the same `options.Json` settings as the default adapter, so casing, property order, ignore conditions, converters and hooks behave the same.

Chain `AddNewtonsoftJsonConventions()` after `AddAspNetConventions()`:

```csharp "Program.cs"
builder.Services
    .AddControllers()
    .AddAspNetConventions(options =>
    {
        options.Json.CaseStyle = CasingStyle.SnakeCase;
    })
    .AddNewtonsoftJsonConventions(settings =>
    {
        // Optional: native JsonSerializerSettings, applied after the conventions
        settings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
    });
```

Native `Json.NET` settings can also be set with `ConfigureAdapter`. See [Reaching native Json settings](#native-json-settings) for both ways.

::: callout info title:"MVC Only:"
The adapter registers on `IMvcBuilder`, so it covers MVC controllers, Razor Pages and the global exception handler. Minimal APIs keep using System.Text.Json, because `Results.Json` and `WriteAsJsonAsync` only accept `System.Text.Json` options. They still follow the conventions you configured.
:::

### Writing a custom adapter {#custom-adapter}

To use another serializer, implement `IJsonSerializerAdapter`. `ConfigureAdapter` creates the adapter with two constructor arguments: the `JsonSerializationOptions` and the optional configure delegate.

Call `BuildTypeRules()` on the options to get the property rules to apply. It returns the rules of the **AspNetConventions** response types, then the rules of `ConfigureTypes`, then the rules found by `ScanAssemblies`, so your adapter produces the same property names, order and ignore conditions as the default one:

```csharp
public class MyJsonAdapter(JsonSerializationOptions options, Action<MySettings>? configure = null)
    : IJsonSerializerAdapter
{
    public MySettings GetOptions()
    {
        JsonTypeRulesSnapshot rules = options.BuildTypeRules();

        // rules.PropertyRules: per-type, per-property name, order and ignore condition
        // rules.GlobalPropertyIgnoreRules: ignore rules by property name, for every type
        // rules.TypeIgnoreRules: ignore rules for every property of a type
        ...
    }

    // ...plus the serialize and deserialize members of IJsonSerializerAdapter
}
```

### Reaching native Json settings {#native-json-settings}

When you need a serializer setting that isn't surfaced on `options.Json` (a custom encoder, a date format, reference loop handling or any other low-level setting), pass a configure delegate to the active adapter and set the native options directly.

The configure delegate runs **after** **AspNetConventions** has applied its own rules, so any settings you change here win:

::: tabs

== tab "System.Text.Json"
```csharp "Program.cs"
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AspNetConventions;
using AspNetConventions.Serialization.Adapters;

builder.Services
    .AddControllers()
    .AddAspNetConventions(options =>
    {
        options.Json.ConfigureAdapter<SystemTextJsonAdapter, JsonSerializerOptions>(serializerOptions =>
        {
            serializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
            serializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
            serializerOptions.Converters.Add(new MoneyJsonConverter());
        });
    });
```

== tab "Newtonsoft.Json (External package)"
```csharp "Program.cs"
using AspNetConventions;
using AspNetConventions.Core.Enums;
using AspNetConventions.Mvc.NewtonsoftJson;
using AspNetConventions.Mvc.NewtonsoftJson.Serialization.Adapters;
using Newtonsoft.Json;

builder.Services
    .AddControllers()
    .AddAspNetConventions(options =>
    {
        options.Json.CaseStyle = CasingStyle.SnakeCase;

        options.Json.ConfigureAdapter<NewtonsoftJsonAdapter, JsonSerializerSettings>(settings =>
        {
            settings.DateFormatString = "yyyy-MM-dd";
            settings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
            settings.Converters.Add(new MoneyNewtonsoftConverter());
        });
    })
    .AddNewtonsoftJsonConventions();

// OR ----------

builder.Services
    .AddControllers()
    .AddAspNetConventions()
    .AddNewtonsoftJsonConventions(settings =>
    {
        settings.DateFormatString = "yyyy-MM-dd";
        settings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
        settings.Converters.Add(new MoneyNewtonsoftConverter());
    });
```
Both ways give the same result. The settings apply to MVC controllers, Razor Pages and the global exception handler.

If you use both, the `ConfigureAdapter` delegate runs first and the `AddNewtonsoftJsonConventions` delegate runs after it, so the latter wins when both set the same option.
:::


---

## Serialization Hooks {#serialization-hooks}

`JsonSerializationHooks` provides four extension points across two phases.

**Startup-time hooks** (run once per type at initialization, then cached by the adapter):

```csharp
// Skip rule processing for internal types
options.Json.Hooks.ShouldSerializeType = type =>
    !type.Namespace?.StartsWith("MyApp.Internal") ?? true;

// Override property names programmatically
options.Json.Hooks.ResolvePropertyName = (clrName, type) =>
    clrName == "Id" ? "identifier" : null;

// Log resolved types and their final JSON property names
options.Json.Hooks.OnTypeResolved = (type, jsonNames) =>
    logger.LogDebug("[JSON] {Type}: {Props}", type.Name, string.Join(", ", jsonNames));
```

**Per-serialization hook** (called on every serialization — keep it fast):

```csharp
// Suppress empty strings from any type
options.Json.Hooks.ShouldSerializeProperty = (instance, value, clrName, type) =>
    value is not string s || s.Length > 0;
```

Property **names** are resolved at startup and cached by the adapter, so they cannot be changed per request through hooks. For per-request name changes, use a custom `ICaseConverter` backed by a scoped service.

See [`JsonSerializationHooks`](./configuration.md#jsonserializationhooks) for the full reference.

---

## Framework Defaults {#framework-defaults}

**AspNetConventions** applies a set of built-in rules to its own response types to ensure sensible defaults out of the box. These rules run before your `ConfigureTypes` delegate, so your configuration can always override them:

| Type | Property | Default rule |
|---|---|---|
| `ApiResponse` | `Metadata` | `WhenWritingNull` |
| `DefaultApiResponse` | `Pagination` | `WhenWritingNull` |
| `PaginationMetadata` | `Links` | `WhenWritingNull` |
| `PaginationMetadata` | `HasNextPage` | `WhenWritingNull` |
| `PaginationMetadata` | `HasPreviousPage` | `WhenWritingNull` |

These defaults keep response payloads lean: navigation links and pagination flags are only included when the response is actually paginated, and metadata blocks are omitted on responses that don't populate them.

---

## Examples {#examples}

Complete working examples demonstrating JSON Serialization configuration.

### Customizing ApiResponse {#customizing-apiresponse}

`ApiResponse` is the abstract base for all standard response envelopes. It exposes `Status`, `StatusCode`, `Message`, and `Metadata`. The example below drops `StatusCode` from the output and moves `Status` to the end, only when present:

```csharp
options.Json.ConfigureTypes = cfg =>
{
    cfg.Type<AspNetConventions.Responses.Models.DefaultApiResponse>(type =>
    {
        // Ignore properties
        type.Property(x => x.StatusCode).Ignore();
        type.Property(x => x.Metadata).Ignore();

        // Custom order
        type.Property(x => x.Status).Order(0);
        type.Property(x => x.Data).Order(1);

        // Conditional ignore
        type.Property(x => x.Message).Order(2)
            .Ignore(IgnoreCondition.WhenWritingNull);
        type.Property(x => x.Pagination).Order(3)
            .Ignore(IgnoreCondition.WhenWritingNull);
    });

    cfg.Type<AspNetConventions.Http.Models.PaginationMetadata>(type =>
    {
        // Ignore pagination Links
        type.Property(x => x.Links).Ignore();
    });
};
```

**Serialized output (success, no message):**
```json
{
  "status": "success",
  "data": { "id": 1, "name": "Alice" }
}
```

---

### Customizing PaginationLinks {#customizing-paginationlinks}

`PaginationMetadata` and `PaginationLinks` holds the metadata for paginated responses. You can rename the properties to a shorter, client-friendly contract:

```csharp
options.Json.ConfigureTypes = cfg =>
{
    cfg.Type<AspNetConventions.Http.Models.PaginationMetadata>(type =>
    {
        type.Property(x => x.totalPages).Name("pages");
        type.Property(x => x.totalRecords).Name("records");
    });

    cfg.Type<AspNetConventions.Http.Models.PaginationLinks>(type =>
    {
        type.Property(x => x.FirstPageUrl).Name("first");
        type.Property(x => x.LastPageUrl).Name("last");
        type.Property(x => x.NextPageUrl).Name("next");
        type.Property(x => x.PreviousPageUrl).Name("prev");
    });
};
```

**Serialized output:**
```json
{
  "status": "success",
  "data": [...],
  "pagination": {
    "pageNumber": 1,
    "pageSize": 25,
    "pages": 40,
    "records": 1000,
    "links": {
      "first": "/api/orders?page=1&page-size=25",
      "last": "/api/orders?page=40&page-size=25",
      "next": "/api/orders?page=2&page-size=25",
      "prev": null
    }
  }
}
```
