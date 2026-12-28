# Exception Handling

**AspNetConventions** provides centralized, application-wide exception handling that catches unhandled exceptions, formats them into consistent error responses, and optionally logs them — all without scattering `try/catch` blocks through your web app.

---

## Why Centralized Exception Handling? {#why-centralized-exception-handling}

Without centralized handling, exceptions lead to inconsistent error responses, duplicated error handling code, and missed logging opportunities.

**Without AspNetConventions:**
```csharp "UserController.cs"
// Repeated try/catch in every controller
[HttpGet("{id}")]
public ActionResult GetUser(int id)
{
    try
    {
        var user = _userService.GetById(id);
        if (user is null)
            return NotFound(new { error = "User not found" });
        return Ok(user);
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Error getting user");
        return StatusCode(500, new { error = "Something went wrong" });
    }
}
```

**With AspNetConventions:**
```csharp "UserController.cs"
// Clean controller code — exceptions handled automatically
[HttpGet("{id}")]
public ActionResult GetUser(int id)
{
    var user = _userService.GetById(id)
        ?? throw new NotFoundException($"User {id}");
    return Ok(user);
}
```

---

## Features {#features}

- **Automatic exception catching** — Intercepts all unhandled exceptions from controllers and Minimal APIs
- **Consistent error responses** — All errors follow the same JSON structure
- **Explicit mapping** — Map an exception to a status code in one line with `Map<TException>()`
- **Safe default** — An exception you did not map is a **500**, so a server bug never looks like a client error
- **Custom exception mappers** — Classes for advanced cases, such as structured error data or log levels
- **Configurable logging** — Control log level and whether to log per exception type
- **Exception hooks** — Intercept exceptions for alerting, telemetry, or custom processing
- **Exclusion support** — Exclude specific exceptions or status codes from handling

---

## How It Works {#how-it-works}

**AspNetConventions** hooks into ASP.NET Core at the framework level so every unhandled exception — regardless of where it originates — flows through the same pipeline. You get a single place to define mappers, configure logging, and attach hooks, without wiring anything per-controller or per-endpoint.

The integration point differs slightly by hosting model, but the pipeline that runs after interception is identical in all cases:

```text
Action: Exception thrown (Controller / Minimal API / Razor Page)
      ↓
Action: Intercepted by AspNetConventions
      ↓
Hook: ShouldHandleAsync
      ↓
Action: Mapper resolution (Mappers → Map<T>() → built-in → 500)
      ↓
Hook: TryHandleAsync
      ↓
Hook: BeforeMappingAsync
      ↓
Action: Mapper.MapException() → ExceptionDescriptor
      ↓
Hook: AfterMappingAsync
      ↓
Action: IErrorResponseBuilder formats the descriptor into a JSON response
      ↓
Response written to the client
```

Because the pipeline is shared, a mapper or hook registered once covers all three hosting models transparently.

### Razor Pages {#razor-pages}

A Razor Page is usually loaded by a browser, which expects HTML. So the JSON error response is only returned when the request accepts JSON, for example a `fetch` call to a page handler with `Accept: application/json`:

| Request | Exception thrown in a page handler |
|---|---|
| Accepts JSON | JSON error response, built by the pipeline above |
| Any other request, such as a browser loading the page | Handled by ASP.NET Core: the developer exception page in Development, or the error page set with `app.UseExceptionHandler("/Error")` |

When the browser gets the error page, the [`TryHandleAsync`](./exception-handling/configuration.md#tryhandleasync) hook still runs, so your logging and telemetry see the exception.

Exceptions thrown while rendering the page, in the `.cshtml`, are not handled by AspNetConventions. They always go to the ASP.NET Core error handling, whatever the request accepts.

---

## Built-in Exception Mappers {#built-in-exception-mappers}

Every exception is handled. Unless you [map it](#mapping-exceptions), it returns **500**, except for these types:

| Exception Type | Status Code | Error Type |
|----------------|-------------|------------|
| `ValidationException` | **400** Bad Request | `VALIDATION_ERROR`, or your [`DefaultValidationType`](./response-formatting/configuration.md#errorresponseoptions) |
| `BadHttpRequestException` | The status code of the exception, such as **400** or **413** | `CLIENT_ERROR` |
| `NotImplementedException` | **501** Not Implemented | `NOT_IMPLEMENTED` |
| `TimeoutException` | **504** Gateway Timeout | `TIMEOUT` |
| `TaskCanceledException` | **503** Service Unavailable | `REQUEST_CANCELLED` |
| `OperationCanceledException` | **503** Service Unavailable | `OPERATION_CANCELLED` |
| Any other exception | **500** Internal Server Error | `UNEXPECTED_ERROR` |

::: callout info title:"<u>Note:</u> Cancellations and Timeouts"
If the client disconnects, the cancellation isn't handled: no one is left to read the response.
:::

### Default Behavior {#default-behavior}

Without any configuration, all unhandled exceptions return a `500 Internal Server Error`:

```json
{
  "status": "failure",
  "statusCode": 500,
  "type": "UNEXPECTED_ERROR",
  "message": "An unexpected error occurred.",
  "errors": [],
  "metadata": {
    "requestType": "GET",
    "timestamp": "2024-01-15T10:30:00.000000Z",
    "traceId": "00-ed89d1cc507c35126d6f0e933984f774-99b8b9a3feb75652-00",
    "path": "/api/users/99"
  }
}
```

Customize default error fallbacks with [`ErrorResponseOptions`](./response-formatting/configuration.md#errorresponseoptions):

```csharp
options.Response.ErrorResponse.DefaultStatusCode = HttpStatusCode.BadRequest;
options.Response.ErrorResponse.DefaultErrorType = "INTERNAL_ERROR";
options.Response.ErrorResponse.DefaultErrorMessage = "An error occurred. If this issue persists please contact us through our help center at help.";
```
---

### Caching {#caching}

Exception responses are sent with `Cache-Control: no-store, no-cache`, even when the action has `[ResponseCache]`, so browsers and proxies do not keep an error after it is fixed. Results you return yourself, such as `NotFound()`, are not affected. To cache a mapped error, [use a hook](./exception-handling/configuration.md#caching-an-error-response).

---

## Mapping Exceptions {#mapping-exceptions}

`Map<TException>()` is the recommended way to give an exception its own response:

```csharp
options.ExceptionHandling
    .Map<OrderNotFoundException>(HttpStatusCode.NotFound, "ORDER_NOT_FOUND");
```

Derived exceptions match too, and the most specific mapped type wins. See [Mapping with `Map<TException>()`](./exception-handling/exception-mappers.md#mapping-with-map) for messages, error types and exception hierarchies.

### Custom Exception Mappers {#custom-exception-mappers}

For advanced cases, such as structured data in `errors`, a log level per exception, or a response that depends on the request, create a mapper class and register it:

```csharp
options.ExceptionHandling.Mappers.Add(new OrderNotFoundExceptionMapper());
```

See [Creating a Mapper Class](./exception-handling/exception-mappers.md#creating-a-custom-mapper) for a complete example.

### Mapper Resolution {#mapper-resolution}

When an exception is thrown, **AspNetConventions** resolves the mapper in this order:

1. **Mapper classes** in `Mappers` — Checked in registration order, first match wins
2. **`Map<TException>()`** — The most specific mapped type wins, in any registration order
3. **Built-in mappers** — `ValidationException`, `TimeoutException`, etc.
4. **Default fallback** — Returns **500** Internal Server Error

### Type Matching {#type-matching}

Mappers use the `CanMapException` method to determine if they can handle an exception:

```csharp
public class HttpExceptionMapper : ExceptionMapper<HttpRequestException>
{
    public override bool CanMapException(Exception exception, RequestDescriptor request)
    {
        // Also handle derived types
        return exception is HttpRequestException;
    }
}
```

See [Exception Mappers](./exception-handling/exception-mappers.md) for complete documentation.

---

## Exception Hooks {#exception-hooks}

Intercept exceptions globally for alerting, telemetry, or custom processing:

```csharp
options.ExceptionHandling.Hooks.ShouldHandleAsync = async (exception, request) =>
{
    // Skip handling for cancelled requests
    if (exception is OperationCanceledException)
        return false;
    return true;
};

options.ExceptionHandling.Hooks.AfterMappingAsync = async (descriptor, mapper, request) =>
{
    // Send critical errors to alerting system
    if (descriptor.LogLevel == LogLevel.Critical)
    {
        await _alertService.SendAlertAsync(descriptor.Exception);
    }
    return descriptor;
};
```

See [`ExceptionHandlingHooks`](./exception-handling/configuration.md#exceptionhandlinghooks) for more information.
