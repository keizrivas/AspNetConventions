# Configuration

Complete reference for all Exception Handling configuration options.

---

## ExceptionHandlingOptions {#exceptionhandlingoptions}

**Namespace:** `AspNetConventions.Configuration.Options`
**Accessed via:** [`options`{.code-left}](../configuration-reference.md#aspnetconventionoptions)`.ExceptionHandling`{.code-right}

Controls how unhandled exceptions are caught, mapped, and formatted across the application.

| Property | Type | Default | Description |
|---|---|---|---|
| `IsEnabled` | `bool` | `true` | Enables or disables global exception handling. When `false`, exceptions propagate normally |
| `Mappers` | `IList<`{.code-left}[`IExceptionMapper`{.code-left .code-right}](#iexceptionmapper)`>`{.code-right} | `[]` | Registered mapper classes. Evaluated in insertion order, before [`Map`](#map) and the built-in mappers |
| `ExcludeStatusCodes` | `HashSet<HttpStatusCode>` | `[]` | When a mapper returns one of these status codes, the exception is re-thrown instead of formatted |
| `ExcludeException` | `HashSet<Type>` | `[]` | Exception types that should bypass handling and propagate normally. Derived types are excluded too |
| `Hooks` | [`ExceptionHandlingHooks`](#exceptionhandlinghooks) | `new()` | Hooks for intercepting the exception handling pipeline |

### Map {#map}

```csharp
public ExceptionHandlingOptions Map<TException>(
    HttpStatusCode statusCode, string? type = null)

public ExceptionHandlingOptions Map<TException>(
    HttpStatusCode statusCode, Func<TException, string?> message, string? type = null)
```

Maps an exception type to a response. Returns the same options instance, so calls can be chained.

**Usage:**
```csharp "Program.cs"
builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        options.ExceptionHandling
            .Map<UserNotFoundException>(HttpStatusCode.NotFound, "USER_NOT_FOUND")
            .Map<InvalidTransactionException>(HttpStatusCode.BadRequest, "INVALID_TRANSACTION")
            .Map<InsufficientFundsException>(
                HttpStatusCode.Conflict,
                exception => "The transaction could not be completed due to insufficient funds.",
                "INSUFFICIENT_FUNDS");
    });
```

See [Mapping with `Map<TException>()`](./exception-mappers.md#mapping-with-map) for examples.

**Status code:** use a code from 400 to 599. See [Status Codes](#status-codes) for the other accepted codes. A rejected code throws an `ArgumentOutOfRangeException` when the application starts.

**Matching:**

- Exceptions derived from `TException` match too. The most specific mapped type wins, regardless of the registration order.
- Mapping the same type twice replaces the first mapping.
- `Map<Exception>()` matches everything, including the exceptions that have a [built-in mapper](../exception-handling.md#built-in-exception-mappers).
- [Minimal API groups](../getting-started.md#withaspnetconventions) inherit the mappings and can add their own without changing the other groups.

**Message:**

| Configuration | Exception details included | Exception details not included |
|---|---|---|
| With `message` | The result of `message` | The result of `message` |
| Without `message`, or it returns `null` | `exception.Message` | The standard reason phrase, such as `"Not Found"` |

Exception details are controlled by [`IncludeExceptionDetails`](../response-formatting/configuration.md#exception-details-behavior), and by default are only included in Development. A status code below 400, or without a standard reason phrase, uses `DefaultErrorMessage`.

The result of `message` is sent in every environment, so [do not expose sensitive information](./exception-mappers.md#custom-message) in it.

**Type:** when `type` is omitted, the response uses [`DefaultErrorType`](../response-formatting/configuration.md#errorresponseoptions) (`"UNEXPECTED_ERROR"`), whatever the status code. It is not derived from the exception class, so internal class names are not exposed. Set `type` when clients need to tell errors apart.

::: callout info title:"Mapping `ValidationException`"
`Map<ValidationException>()` replaces the built-in mapper, so the response no longer lists the validation errors of each member. Use a mapper class to change the status code and keep them.
:::

### ScanAssemblies {#scanassemblies}

```csharp
public void ScanAssemblies(params Assembly[] assemblies)
```

Scans the specified assemblies for all concrete, non-generic implementations of [`IExceptionMapper`](#iexceptionmapper) (including subclasses of `ExceptionMapper<TException>`) that expose a public parameterless constructor, and registers each instance in [`Mappers`](#registering-custom-mappers). Mapper types already present in `Mappers` are skipped, so scanning composes safely with mappers added manually.

**Usage:**
```csharp
// Single assembly
options.ExceptionHandling.ScanAssemblies(typeof(OrderNotFoundExceptionMapper).Assembly);

// Multiple assemblies
options.ExceptionHandling.ScanAssemblies(
    typeof(OrderNotFoundExceptionMapper).Assembly,
    typeof(PaymentFailedExceptionMapper).Assembly);
```

See [Registering via Assembly Scanning](./exception-mappers.md#registering-via-assembly-scanning) for more details.

### Disabling Exception Handling {#disabling-exception-handling}

```csharp "Program.cs"
builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        // Exceptions propagate normally — no interception
        options.ExceptionHandling.IsEnabled = false;
    });
```

### Excluding Status Codes {#excluding-status-codes}

Prevent specific HTTP status codes from being reformatted — useful when other middleware handles certain responses:

```csharp
options.ExceptionHandling.ExcludeStatusCodes.Add(HttpStatusCode.NotFound);
options.ExceptionHandling.ExcludeStatusCodes.Add(HttpStatusCode.Unauthorized);
options.ExceptionHandling.ExcludeStatusCodes.Add(HttpStatusCode.Forbidden);
```

When a mapper or [`Map`](#map) returns an excluded status code, the exception is re-thrown to be handled by other middleware. The check uses the status code returned by the mapper (after the `AfterMappingAsync` hook), not the current response status code.

### Excluding Exception Types {#excluding-exception-types}

Allow specific exception types to bypass the handler entirely and propagate up the pipeline. Types derived from an excluded type are excluded too, so this also covers `TaskCanceledException`:

```csharp
options.ExceptionHandling.ExcludeException.Add(typeof(OperationCanceledException));
```

---

## IExceptionMapper {#iexceptionmapper}

**Namespace:** `AspNetConventions.ExceptionHandling.Abstractions`

The contract that all exception mappers must implement. Custom mappers registered in [`ExceptionHandlingOptions`{.code-left}](#exceptionhandlingoptions)`.Mappers`{.code-right} must implement this interface.

| Member | Signature | Description |
|---|---|---|
| `CanMapException` | `(Exception, `{.code-left}[`RequestDescriptor`{.code-left .code-right}](../response-formatting/configuration.md#requestdescriptor)`)  →  bool`{.code-right} | Returns `true` if this mapper handles the given exception |
| `MapException` | `(Exception, `{.code-left}[`RequestDescriptor`{.code-left .code-right}](../response-formatting/configuration.md#requestdescriptor)`)  →  `{.code-left .code-right}[`ExceptionDescriptor`{.code-right}](#exceptiondescriptor) | Produces the [`ExceptionDescriptor`](#exceptiondescriptor) that controls the error response |

### Implementing IExceptionMapper {#implementing-iexceptionmapper}

The recommended approach is to extend the abstract `ExceptionMapper<TException>` base class, which provides a strongly-typed implementation of `IExceptionMapper`:

```csharp "OrderNotFoundExceptionMapper.cs"
public class OrderNotFoundExceptionMapper : ExceptionMapper<OrderNotFoundException>
{
    public override ExceptionDescriptor MapException(
        OrderNotFoundException exception,
        RequestDescriptor request)
    {
        return new ExceptionDescriptor
        {
            StatusCode = HttpStatusCode.NotFound,
            Type = "ORDER_NOT_FOUND",
            Message = exception.Message
        };
    }
}
```

For cases where you need to handle multiple exception types in a single mapper, implement `IExceptionMapper` directly:

```csharp "PaymentExceptionMapper.cs"
public class PaymentExceptionMapper : IExceptionMapper
{
    public bool CanMapException(Exception exception, RequestDescriptor request) =>
        exception is PaymentFailedException or PaymentDeclinedException;

    public ExceptionDescriptor MapException(Exception exception, RequestDescriptor request)
    {
        var statusCode = exception is PaymentDeclinedException
            ? HttpStatusCode.UnprocessableEntity
            : HttpStatusCode.BadGateway;

        return new ExceptionDescriptor
        {
            StatusCode = statusCode,
            Type = "PAYMENT_ERROR",
            Message = exception.Message
        };
    }
}
```

::: callout warning title:"<u>Do not widen</u> `ExceptionMapper<TException>.CanMapException`"
`ExceptionMapper<TException>` only maps exceptions of type `TException`: it throws `InvalidOperationException` when asked to map any other type. Overriding `CanMapException` to accept additional exception types therefore fails at runtime. To handle several unrelated exception types in one mapper, implement `IExceptionMapper` directly as shown above. Overriding `CanMapException` to accept *fewer* exceptions (for example, based on the request) is safe.
:::

---

### Registering Custom Mappers {#registering-custom-mappers}

Add instances of your `ExceptionMapper<T>` implementations to the `Mappers` set:

```csharp "Program.cs"
builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        options.ExceptionHandling.Mappers.Add(new NotFoundExceptionMapper());
        options.ExceptionHandling.Mappers.Add(new PaymentFailedExceptionMapper());
        options.ExceptionHandling.Mappers.Add(new RateLimitExceptionMapper());
    });
```

### Resolution Order {#resolution-order}

When an exception is thrown, mappers are resolved in this order:

1. **Mapper classes** in `Mappers`, evaluated in insertion order — first match wins
2. **[`Map<TException>()`](#map)** — the most specific mapped type wins
3. **Built-in mappers** for `ValidationException`, `BadHttpRequestException`, `NotImplementedException`, `TimeoutException`, `TaskCanceledException` and `OperationCanceledException`
4. **Final fallback** for any other exception (returns 500)

Built-in mappers set the status code and type only. The exception message is used as the response message when exception details are enabled ([`IncludeExceptionDetails`](../response-formatting/configuration.md#exception-details-behavior), which defaults to the Development environment). Otherwise the response uses `DefaultErrorMessage`, or `DefaultValidationMessage` for a `ValidationException`, so exception messages are not disclosed in production by default. Mapper classes control the message themselves, and `Map` follows [its own message rules](#map).

If a mapper throws, both exceptions are logged and the original one is handled as an unmapped exception.

### Replacing Built-in Mappers {#replacing-built-in-mappers}

To override a built-in mapper, map that exception type:

```csharp
// This replaces the built-in TimeoutException mapper
options.ExceptionHandling.Map<TimeoutException>(HttpStatusCode.BadGateway, "UPSTREAM_TIMEOUT");
```

`Map` and mapper classes always take precedence over the built-in mappers.

---

## ExceptionDescriptor {#exceptiondescriptor}

The `ExceptionDescriptor` is produced by mappers and controls the error response:

| Property | Type | Default | Description |
|----------|------|---------|-------------|
| `StatusCode` | `HttpStatusCode?` | — | HTTP status code for the response. See [Status Codes](#status-codes) |
| `Type` | `string?` | — | Machine-readable error code (e.g., `"ORDER_NOT_FOUND"`) |
| `Message` | `string?` | — | Human-readable error message |
| `Value` | `object?` | `null` | Structured error data. The `errors` field is always an array: a single object is sent as its only item |
| `ShouldLog` | `bool` | `true` | Whether to log this exception. It does not affect the exception details in the response, which depend only on [`IncludeExceptionDetails`](../response-formatting/configuration.md#exception-details-behavior) |
| `LogLevel` | `LogLevel` | `Error` | Log level when `ShouldLog` is `true` |
| `Exception` | `Exception?` | — | Original exception (set automatically) |

### Status Codes {#status-codes}

[`Map`](#map), `ExceptionDescriptor` (from a mapper class or the `AfterMappingAsync` hook) and [`DefaultStatusCode`](../response-formatting/configuration.md#errorresponseoptions) accept the same status codes:

| Status code | Accepted | Use |
|---|---|---|
| 400–599 | Yes | **Recommended.** Clients, proxies and monitoring tools recognize the response as an error |
| 200–399, except 204, 205 and 304 | Yes | Compatibility only, for example with an existing client that expects 200 for every response |
| 204, 205, 304 | No | These responses cannot carry a body, so the client would not see the error |
| Any other code | No | Not a valid final HTTP status code |

The response body always has `"status": "failure"`, even when the status code is 2xx or 3xx.

A rejected code is handled as early as possible:

- `Map` and `DefaultStatusCode` throw an `ArgumentOutOfRangeException` when the application starts.
- An `ExceptionDescriptor` is created during the request, so a warning is logged with the exception type and the rejected code, and the client receives the default error response (**500**, unless you change `DefaultStatusCode`).

### Generic ExceptionDescriptor {#generic-exceptiondescriptor}

For strongly-typed values, use `ExceptionDescriptor<TValue>`:

```csharp
public override ExceptionDescriptor MapException(
    OrderNotFoundException exception,
    RequestDescriptor request)
{
    return new ExceptionDescriptor<OrderErrorDetails>
    {
        StatusCode = HttpStatusCode.NotFound,
        Type = "ORDER_NOT_FOUND",
        Message = exception.Message,
        Value = new OrderErrorDetails
        {
            OrderId = exception.OrderId,
            Reason = "Order does not exist"
        }
    };
}
```

---

## ExceptionHandlingHooks {#exceptionhandlinghooks}

**Namespace:** `AspNetConventions.Core.Hooks`
**Accessed via:** [`options`{.code-left}](../configuration-reference.md#aspnetconventionoptions)`.`{.code-left .code-right}[`ExceptionHandling`{.code-left .code-right}](#exceptionhandlingoptions)`.Hooks`{.code-right}

Hooks provide fine-grained control over the exception handling pipeline. All hooks are asynchronous.

| Property | Delegate Signature | Description |
|---|---|---|
| `TryHandleAsync` | `(Exception) → Task` | Global exception observer. Runs for the exceptions AspNetConventions handles across Minimal APIs, MVC Controllers, and Razor Pages — without affecting the normal handling pipeline |
| `ShouldHandleAsync` | `(Exception, `{.code-left}[`RequestDescriptor`{.code-left .code-right}](../response-formatting/configuration.md#requestdescriptor)`) → Task<bool>`{.code-right} | Return `false` to skip handling for a specific exception |
| `BeforeMappingAsync` | `(`{.code-left}[`IExceptionMapper`{.code-left .code-right}](#iexceptionmapper)`, `{.code-left .code-right}[`RequestDescriptor`{.code-left .code-right}](../response-formatting/configuration.md#requestdescriptor)`) → Task<`{.code-left .code-right}[`IExceptionMapper`{.code-left .code-right}](#iexceptionmapper)`>`{.code-right} | Called before mapping. Can replace the mapper |
| `AfterMappingAsync` | `(`{.code-left}[`ExceptionDescriptor`{.code-left .code-right}](#exceptiondescriptor)`, `{.code-left .code-right}[`IExceptionMapper`{.code-left .code-right}](#iexceptionmapper)`, `{.code-left .code-right}[`RequestDescriptor`{.code-left .code-right}](../response-formatting/configuration.md#requestdescriptor)`) → Task<`{.code-right .code-left}[`ExceptionDescriptor`{.code-left .code-right}](#exceptiondescriptor)`>`{.code-right} | Called after mapping. Can modify the descriptor |

### ShouldHandleAsync {#shouldhandleasync}

Determine whether an exception should be handled:

```csharp
options.ExceptionHandling.Hooks.ShouldHandleAsync = async (exception, request) =>
{
    // Skip handling for cancelled requests
    if (exception is OperationCanceledException)
        return false;

    // Skip handling for specific paths
    if (request.Path.StartsWith("/health"))
        return false;

    return true;
};
```

### BeforeMappingAsync {#beforemappingasync}

Intercept before the mapper runs:

```csharp
options.ExceptionHandling.Hooks.BeforeMappingAsync = async (mapper, request) =>
{
    // Log which mapper is being used
    _logger.LogDebug(
        "Handling exception with mapper: {MapperType}",
        mapper.GetType().Name);

    // Optionally replace the mapper
    return mapper;
};
```

### AfterMappingAsync {#aftermappingasync}

Modify the descriptor after mapping, or return a new one. A status code, type or message that is not set gets the default of [`ErrorResponseOptions`](../response-formatting/configuration.md#errorresponseoptions):

```csharp
options.ExceptionHandling.Hooks.AfterMappingAsync = async (descriptor, mapper, request) =>
{
    // Add correlation ID to all error responses
    var correlationId = request.HttpContext.Request.Headers["X-Correlation-Id"].ToString();

    if (!string.IsNullOrEmpty(correlationId))
    {
        descriptor.Value = new
        {
            OriginalValue = descriptor.Value,
            CorrelationId = correlationId
        };
    }

    // Send alerts for critical errors
    if (descriptor.LogLevel == LogLevel.Critical)
    {
        await _alertService.SendCriticalAlertAsync(descriptor.Exception);
    }

    return descriptor;
};
```

#### Caching an Error Response {#caching-an-error-response}

Exception responses are not cached by default. To cache one, for example a 404 behind a CDN, set the header just before the response is sent:

```csharp
options.ExceptionHandling.Hooks.AfterMappingAsync = (descriptor, mapper, request) =>
{
    if (descriptor.StatusCode == HttpStatusCode.NotFound)
    {
        var response = request.HttpContext.Response;

        // OnStarting is required: a header set directly here is replaced by the default
        response.OnStarting(() =>
        {
            response.Headers.CacheControl = "public, max-age=60";
            return Task.CompletedTask;
        });
    }

    return Task.FromResult(descriptor);
};
```

Avoid caching 5xx responses: clients would keep seeing the error after it is fixed.

### TryHandleAsync {#tryhandleasync}

A global exception observer that runs for the unhandled exceptions of Minimal APIs, MVC Controllers, and Razor Pages. It does **not** override the pipeline — mapper resolution, logging, and response building all continue normally.

It also runs when a browser loads a Razor Page and the exception goes to the [ASP.NET Core error page](../exception-handling.md#razor-pages). It does not run for:

- Exceptions listed in `ExcludeException`
- Cancellations caused by the client disconnecting
- Exceptions thrown while rendering a view or page (the `.cshtml`). They go to the ASP.NET Core error handling, and only reach this hook if the app calls `app.UseExceptionHandler()` without a path, which AspNetConventions configures

Use it as a central place for cross-cutting concerns like structured logging, alerting, or telemetry:

```csharp
options.ExceptionHandling.Hooks.TryHandleAsync = async (exception) =>
{
    // Centralized logging for all unhandled exceptions
    _logger.LogError(exception, "Unhandled exception: {Message}", exception.Message);

    // Send to external observability platform
    await _telemetry.TrackExceptionAsync(exception);
};
```

::: callout info title:"Observer Only"
`TryHandleAsync` is a side-effect hook. It does not replace the mapper, modify the response, or short-circuit the pipeline. The normal exception handling flow always continues after it runs.
:::

---

## Default Values Reference {#default-values-reference}

| Option | Default |
|---|---|
| `Exceptions.IsEnabled` | `true` |
| `Exceptions.Mappers` | `[]` (empty) |
| `Exceptions.ExcludeStatusCodes` | `[]` (empty) |
| `Exceptions.ExcludeException` | `[]` (empty) |
| `ExceptionDescriptor.ShouldLog` | `true` |
| `ExceptionDescriptor.LogLevel` | `Error` |
