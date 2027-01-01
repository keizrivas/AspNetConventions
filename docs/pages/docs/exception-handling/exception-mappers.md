# Exception Mappers

Mapping an exception gives it its own error response: a status code, an error type and a message. An exception you do not map returns **500**, except for a few [built-in mappers](../exception-handling.md#built-in-exception-mappers).

There are two ways to map an exception. Start with `Map<TException>()`, and create a mapper class when you need more:

| Option | Best for |
|---|---|
| [`Map<TException>()`](#mapping-with-map) | • Simple mappings: a status code, a type and a message<br>• Exceptions already in your codebase, without changing them<br>• Exceptions from .NET or third-party libraries<br>• One rule for a whole family of exceptions, through their base class |
| [Mapper class](#creating-a-custom-mapper) | • Structured data in `errors`<br>• A status code or type that depends on the exception's own properties<br>• A response that depends on the request, such as its path or method<br>• A custom log level, or no logging, for expected exceptions<br>• Matching only some cases, by overriding `CanMapException`<br>• Logic that needs [injected services](#mappers-with-dependencies) |

You can use both in the same application. When both match an exception, the mapper class wins.

---

## Mapping with `Map<TException>()` {#mapping-with-map}

Call `Map` once per exception type. The calls can be chained:

```csharp "Program.cs"
builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        options.ExceptionHandling
            .Map<ProductNotFoundException>(HttpStatusCode.NotFound, "PRODUCT_NOT_FOUND")
            .Map<CartExpiredException>(HttpStatusCode.Gone, "CART_EXPIRED")
            .Map<OutOfStockException>(
                HttpStatusCode.Conflict,
                exception => "This product is out of stock.",
                "OUT_OF_STOCK");
    });
```

When a `ProductNotFoundException` is thrown, the response in production is:

```json
{
  "status": "failure",
  "statusCode": 404,
  "type": "PRODUCT_NOT_FOUND",
  "message": "Not Found",
  "errors": [],
  "metadata": { ... }
}
```

See [`Map`](./configuration.md#map) for the signatures and the exact rules.

Use status codes from 400 to 599, with `Map` and with mapper classes. Other codes are only meant for [compatibility with existing clients](./configuration.md#status-codes).

### Custom Message {#custom-message}

Without a message, the response uses the exception message in Development and the standard reason phrase of the status code, such as `"Not Found"`, in production. Pass a function to send your own message in every environment:

```csharp
options.ExceptionHandling.Map<OutOfStockException>(
    HttpStatusCode.Conflict,
    exception => $"Only {exception.UnitsLeft} units are left.",
    "OUT_OF_STOCK");
```

If the function returns `null`, the message is chosen as if you had not passed one.

::: callout warning title:"The message is sent in production"
`exception => exception.Message` exposes the exception message to every client. Only use it for your own exceptions, when you write their messages for clients to read.
:::

### Error Type {#error-type}

The error type is optional. Without it, the response uses `DefaultErrorType`, which is `"UNEXPECTED_ERROR"`, whatever the status code:

```csharp
// 410 with the type "UNEXPECTED_ERROR"
options.ExceptionHandling.Map<CartExpiredException>(HttpStatusCode.Gone);

// 410 with the type "CART_EXPIRED"
options.ExceptionHandling.Map<CartExpiredException>(HttpStatusCode.Gone, "CART_EXPIRED");
```

Set it when clients need to tell errors apart. It is never derived from the exception class, so your internal class names are not exposed. To change the default, see [`ErrorResponseOptions`](../response-formatting/configuration.md#errorresponseoptions).

### Exception Hierarchies {#exception-hierarchies}

A mapping also applies to derived exceptions, and the most specific mapped type wins. Map a base class once, then override only the exceptions that need a different response:

```csharp
public class CouponException(string message) : Exception(message);
public class InvalidCouponException(string message) : CouponException(message);
public class CouponAlreadyUsedException(string message) : CouponException(message);

options.ExceptionHandling
    .Map<CouponException>(HttpStatusCode.BadRequest, "COUPON_ERROR")
    .Map<CouponAlreadyUsedException>(HttpStatusCode.Conflict, "COUPON_ALREADY_USED");
```

| Exception thrown | Response |
|---|---|
| `InvalidCouponException` | **400** `COUPON_ERROR` |
| `CouponAlreadyUsedException` | **409** `COUPON_ALREADY_USED` |

The registration order does not matter. If you map the same type twice, the last mapping is used.

### Minimal API Groups {#minimal-api-groups}

A group inherits the mappings from `AddMinimalApiConventions()`. It can add or replace mappings without changing the other groups:

```csharp "Program.cs"
builder.Services.AddMinimalApiConventions(options =>
    options.ExceptionHandling.Map<ProductNotFoundException>(HttpStatusCode.NotFound, "PRODUCT_NOT_FOUND"));

var app = builder.Build();

// Uses both mappings
app.MapGroup("cart").WithAspNetConventions(options =>
    options.ExceptionHandling.Map<CartExpiredException>(HttpStatusCode.Gone, "CART_EXPIRED"));

// Only uses the ProductNotFoundException mapping
app.MapGroup("catalog").WithAspNetConventions();
```

---

## Creating a Mapper Class {#creating-a-custom-mapper}

A mapper class controls the whole [`ExceptionDescriptor`](#building-exceptiondescriptor), including the structured data and the logging. Take an exception that carries data:

```csharp "OrderNotFoundException.cs"
public class OrderNotFoundException : Exception
{
    public int OrderId { get; }

    public OrderNotFoundException(int orderId)
        : base($"Order {orderId} was not found.")
        => OrderId = orderId;
}
```

Inherit from `ExceptionMapper<TException>` and implement the `MapException` method:

```csharp "OrderNotFoundExceptionMapper.cs"
using System.Net;
using AspNetConventions.ExceptionHandling.Mappers;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Http.Services;
using Microsoft.Extensions.Logging;

public class OrderNotFoundExceptionMapper : ExceptionMapper<OrderNotFoundException>
{
    public override ExceptionDescriptor MapException(
        OrderNotFoundException exception,
        RequestDescriptor request)
    {
        return new ExceptionDescriptor
        {
            Type = "ORDER_NOT_FOUND",
            StatusCode = HttpStatusCode.NotFound,
            Message = exception.Message,
            Value = new { exception.OrderId },
            LogLevel = LogLevel.Warning,
            ShouldLog = true
        };
    }
}
```

**Response:**
```json
{
  "status": "failure",
  "statusCode": 404,
  "type": "ORDER_NOT_FOUND",
  "message": "Order 123 was not found.",
  "errors": [
    { "orderId": 123 }
  ],
  "metadata": { ... }
}
```

### Registering Your Mapper {#registering-your-mapper}

```csharp "Program.cs"
builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        options.ExceptionHandling.Mappers.Add(new OrderNotFoundExceptionMapper());
    });
```

### Registering via Assembly Scanning {#registering-via-assembly-scanning}

Instead of adding each mapper by hand, use `ScanAssemblies` to discover and register every mapper in one or more assemblies automatically:

```csharp "Program.cs"
builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        // Discovers all IExceptionMapper implementations in the given assembly
        options.ExceptionHandling.ScanAssemblies(typeof(OrderNotFoundExceptionMapper).Assembly);
    });
```

Mappers that require constructor dependencies are skipped, register those manually (see [Mappers with Dependencies](#mappers-with-dependencies)).

Scanning composes safely with manual registration. A mapper type already present in `Mappers` is not added again, so you can combine both approaches:

```csharp
// Scan a project, then add a dependency-injected mapper manually
options.ExceptionHandling.ScanAssemblies(typeof(OrderNotFoundExceptionMapper).Assembly);
options.ExceptionHandling.Mappers.Add(loggingExceptionMapper);
```

---

## Building ExceptionDescriptor {#building-exceptiondescriptor}

The `ExceptionDescriptor` controls every aspect of the error response:

### Simple Descriptor {#simple-descriptor}

```csharp
return new ExceptionDescriptor
{
    Type = "INVALID_REQUEST",
    StatusCode = HttpStatusCode.BadRequest,
    Message = "The request was invalid."
};
```

### Full Descriptor {#full-descriptor}

```csharp
return new ExceptionDescriptor
{
    Type = "PAYMENT_FAILED",
    StatusCode = HttpStatusCode.PaymentRequired,
    Message = "Payment processing failed.",
    Value = new
    {
        TransactionId = exception.TransactionId,
        ErrorCode = exception.ErrorCode,
        Reason = exception.Reason
    },
    ShouldLog = true,
    LogLevel = LogLevel.Critical
};
```

See [`ExceptionDescriptor`](./configuration.md#exceptiondescriptor) for more information.

---

## Common Mapper Patterns {#common-mapper-patterns}

These examples are classes because they return structured data or change the logging. If you only need a status code, a type and a message, use [`Map<TException>()`](#mapping-with-map).

### Not Found Exception {#not-found-exception}

```csharp "ResourceNotFoundException.cs"
public class ResourceNotFoundException : Exception
{
    public string ResourceType { get; }
    public string ResourceId { get; }

    public ResourceNotFoundException(string resourceType, string resourceId)
        : base($"{resourceType} '{resourceId}' was not found.")
    {
        ResourceType = resourceType;
        ResourceId = resourceId;
    }
}

public class ResourceNotFoundExceptionMapper : ExceptionMapper<ResourceNotFoundException>
{
    public override ExceptionDescriptor MapException(
        ResourceNotFoundException exception,
        RequestDescriptor request)
    {
        return new ExceptionDescriptor
        {
            Type = "RESOURCE_NOT_FOUND",
            StatusCode = HttpStatusCode.NotFound,
            Message = exception.Message,
            Value = new
            {
                exception.ResourceType,
                exception.ResourceId
            },
            LogLevel = LogLevel.Warning
        };
    }
}
```

### Validation Exception {#validation-exception}

```csharp "BusinessValidationException.cs"
public class BusinessValidationException : Exception
{
    public Dictionary<string, string[]> Errors { get; }

    public BusinessValidationException(Dictionary<string, string[]> errors)
        : base("Business validation failed.")
    {
        Errors = errors;
    }
}

public class BusinessValidationExceptionMapper : ExceptionMapper<BusinessValidationException>
{
    public override ExceptionDescriptor MapException(
        BusinessValidationException exception,
        RequestDescriptor request)
    {
        return new ExceptionDescriptor
        {
            Type = "BUSINESS_VALIDATION_ERROR",
            StatusCode = HttpStatusCode.UnprocessableEntity,
            Message = exception.Message,
            Value = new ValidationErrors(exception.Errors), // Keys follow the response naming convention
            ShouldLog = false  // Expected validation errors don't need logging
        };
    }
}
```

### Conflict Exception {#conflict-exception}

```csharp "DuplicateEntityException.cs"
public class DuplicateEntityException : Exception
{
    public string EntityType { get; }
    public string ConflictingField { get; }
    public object ConflictingValue { get; }

    public DuplicateEntityException(string entityType, string field, object value)
        : base($"A {entityType} with {field} '{value}' already exists.")
    {
        EntityType = entityType;
        ConflictingField = field;
        ConflictingValue = value;
    }
}

public class DuplicateEntityExceptionMapper : ExceptionMapper<DuplicateEntityException>
{
    public override ExceptionDescriptor MapException(
        DuplicateEntityException exception,
        RequestDescriptor request)
    {
        return new ExceptionDescriptor
        {
            Type = "DUPLICATE_ENTITY",
            StatusCode = HttpStatusCode.Conflict,
            Message = exception.Message,
            Value = new
            {
                EntityType = exception.EntityType,
                Field = exception.ConflictingField,
                Value = exception.ConflictingValue
            },
            LogLevel = LogLevel.Warning
        };
    }
}
```

### Rate Limit Exception {#rate-limit-exception}

```csharp "RateLimitExceededException.cs"
public class RateLimitExceededException : Exception
{
    public int RetryAfterSeconds { get; }
    public string Limit { get; }

    public RateLimitExceededException(int retryAfter, string limit)
        : base("Rate limit exceeded.")
    {
        RetryAfterSeconds = retryAfter;
        Limit = limit;
    }
}

public class RateLimitExceptionMapper : ExceptionMapper<RateLimitExceededException>
{
    public override ExceptionDescriptor MapException(
        RateLimitExceededException exception,
        RequestDescriptor request)
    {
        return new ExceptionDescriptor
        {
            Type = "RATE_LIMIT_EXCEEDED",
            StatusCode = HttpStatusCode.TooManyRequests,
            Message = $"Rate limit exceeded. Retry after {exception.RetryAfterSeconds} seconds.",
            Value = new
            {
                RetryAfterSeconds = exception.RetryAfterSeconds,
                Limit = exception.Limit
            },
            ShouldLog = false  // Expected condition, no need to log
        };
    }
}
```

### External Service Exception {#external-service-exception}

```csharp "ExternalServiceException.cs"
public class ExternalServiceException : Exception
{
    public string ServiceName { get; }
    public int? ServiceErrorCode { get; }

    public ExternalServiceException(string serviceName, string message, int? errorCode = null)
        : base(message)
    {
        ServiceName = serviceName;
        ServiceErrorCode = errorCode;
    }
}

public class ExternalServiceExceptionMapper : ExceptionMapper<ExternalServiceException>
{
    public override ExceptionDescriptor MapException(
        ExternalServiceException exception,
        RequestDescriptor request)
    {
        return new ExceptionDescriptor
        {
            Type = "EXTERNAL_SERVICE_ERROR",
            StatusCode = HttpStatusCode.BadGateway,
            Message = $"External service '{exception.ServiceName}' is unavailable.",
            Value = new
            {
                Service = exception.ServiceName,
                ErrorCode = exception.ServiceErrorCode
            },
            LogLevel = LogLevel.Error
        };
    }
}
```

---

## Mappers with Dependencies {#mappers-with-dependencies}

For mappers that need injected services, create them with dependencies and register appropriately:

```csharp "LoggingExceptionMapper.cs"
public class LoggingExceptionMapper : ExceptionMapper<MyException>
{
    private readonly ILogger<LoggingExceptionMapper> _logger;
    private readonly IMetricsService _metrics;

    public LoggingExceptionMapper(
        ILogger<LoggingExceptionMapper> logger,
        IMetricsService metrics)
    {
        _logger = logger;
        _metrics = metrics;
    }

    public override ExceptionDescriptor MapException(
        MyException exception,
        RequestDescriptor request)
    {
        // Use injected services
        _metrics.IncrementCounter("my_exception_count");

        return new ExceptionDescriptor
        {
            Type = "MY_ERROR",
            StatusCode = HttpStatusCode.InternalServerError,
            Message = exception.Message
        };
    }
}

// Registration with DI
var serviceProvider = builder.Services.BuildServiceProvider();
var mapper = new LoggingExceptionMapper(
    serviceProvider.GetRequiredService<ILogger<LoggingExceptionMapper>>(),
    serviceProvider.GetRequiredService<IMetricsService>());

builder.Services.AddControllers()
    .AddAspNetConventions(options =>
    {
        options.ExceptionHandling.Mappers.Add(mapper);
    });
```

---

## Logging Best Practices {#logging-best-practices}

**When to Log:**

| Scenario | ShouldLog | LogLevel |
|----------|-----------|----------|
| Unexpected errors | `true` | `Error` or `Critical` |
| Client errors (bad input) | `true` | `Warning` |
| Validation failures | `false` | — |
| Rate limiting | `false` | — |
| Not found (expected) | `true` | `Warning` or `Information` |
| External service failures | `true` | `Error` |

`ShouldLog = false` only disables logging. The exception details in the response metadata, including the stack trace, depend only on [`IncludeExceptionDetails`](../response-formatting/configuration.md#exception-details-behavior).

**Log Level Guidelines:**

```csharp
// Critical — System is unusable
LogLevel = LogLevel.Critical  // Database down, critical service failure

// Error — Operation failed
LogLevel = LogLevel.Error     // Unexpected exceptions, failed operations

// Warning — Something unexpected but handled
LogLevel = LogLevel.Warning   // Not found, invalid arguments

// Information — Normal operation details
LogLevel = LogLevel.Information  // Successful but noteworthy events
```