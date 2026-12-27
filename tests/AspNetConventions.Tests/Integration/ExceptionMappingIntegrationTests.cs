using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling.Mappers;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Http.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// End-to-end tests for exception mapping, and for logging and exception details, in every hosting model.
/// </summary>
public class ExceptionMappingIntegrationTests
{
    private const string Production = "Production";
    private const string Development = "Development";
    private const string DefaultMessage = "An unexpected error occurred.";

    public enum Host
    {
        Mvc,
        MinimalApi,
        RazorPages,
    }

    private static Task<WebApplication> StartAsync(
        Host host,
        string environment,
        Action<AspNetConventionOptions>? configure = null,
        ILoggerProvider? loggerProvider = null)
    {
        return TestApp.StartAsync(
            builder =>
            {
                if (loggerProvider != null)
                {
                    builder.Logging.AddProvider(loggerProvider);
                }

                switch (host)
                {
                    case Host.Mvc:
                        builder.AddControllersWithConventions(configure);
                        break;
                    case Host.MinimalApi:
                        builder.Services.AddMinimalApiConventions(configure);
                        break;
                    default:
                        builder.Services
                            .AddRazorPages()
                            .ConfigureApplicationPartManager(manager =>
                                manager.ApplicationParts.Add(new CompiledRazorAssemblyPart(typeof(TestApp).Assembly)))
                            .AddAspNetConventions(configure);
                        break;
                }
            },
            app =>
            {
                switch (host)
                {
                    case Host.Mvc:
                        app.MapControllers();
                        break;
                    case Host.MinimalApi:
                        app.MapGroup("")
                            .WithAspNetConventions()
                            .MapGet("/mapping-probe", IResult (string name) => throw ProbeExceptions.Create(name));
                        break;
                    default:
                        app.MapRazorPages();
                        break;
                }
            },
            environment);
    }

    private static async Task<(HttpStatusCode StatusCode, string Body, JsonElement Json)> GetAsync(
        WebApplication app, string url)
    {
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.GetAsync(new Uri(url, UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);

        return (response.StatusCode, body, document.RootElement.Clone());
    }

    private static Task<(HttpStatusCode StatusCode, string Body, JsonElement Json)> ThrowAsync(
        WebApplication app, Host host, string name)
        => GetAsync(app, host == Host.RazorPages
            ? $"/probe-throw?handler=Named&name={name}"
            : $"/mapping-probe?name={name}");

    [Theory]
    [InlineData(Host.Mvc)]
    [InlineData(Host.MinimalApi)]
    [InlineData(Host.RazorPages)]
    public async Task UnmappedExceptions_InProduction_ReturnTheGeneric500(Host host)
    {
        await using var app = await StartAsync(host, Production);

        foreach (var name in new[]
        {
            "domain", "argument", "argument-null", "argument-range", "unauthorized", "security", "key", "file",
            "directory", "invalid-operation", "disposed",
        })
        {
            var (statusCode, body, json) = await ThrowAsync(app, host, name);

            Assert.Equal(HttpStatusCode.InternalServerError, statusCode);
            Assert.Equal("UNEXPECTED_ERROR", json.GetProperty("type").GetString());
            Assert.Equal(DefaultMessage, json.GetProperty("message").GetString());
            Assert.DoesNotContain(ProbeExceptions.Secret, body, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(Host.Mvc)]
    [InlineData(Host.MinimalApi)]
    [InlineData(Host.RazorPages)]
    public async Task UnmappedException_InDevelopment_Returns500WithTheExceptionMessage(Host host)
    {
        await using var app = await StartAsync(host, Development);

        var (statusCode, _, json) = await ThrowAsync(app, host, "key");

        Assert.Equal(HttpStatusCode.InternalServerError, statusCode);
        Assert.Equal("UNEXPECTED_ERROR", json.GetProperty("type").GetString());
        Assert.Equal(ProbeExceptions.Secret, json.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData(Host.Mvc, Production, "Not Found")]
    [InlineData(Host.Mvc, Development, ProbeExceptions.Secret)]
    [InlineData(Host.MinimalApi, Production, "Not Found")]
    [InlineData(Host.MinimalApi, Development, ProbeExceptions.Secret)]
    [InlineData(Host.RazorPages, Production, "Not Found")]
    [InlineData(Host.RazorPages, Development, ProbeExceptions.Secret)]
    public async Task MappedException_WithoutMessage(Host host, string environment, string expectedMessage)
    {
        await using var app = await StartAsync(host, environment, options =>
            options.ExceptionHandling.Map<ProbeDomainException>(HttpStatusCode.NotFound));

        // Derived from the mapped type
        var (statusCode, body, json) = await ThrowAsync(app, host, "duplicate");

        Assert.Equal(HttpStatusCode.NotFound, statusCode);
        Assert.Equal("UNEXPECTED_ERROR", json.GetProperty("type").GetString());
        Assert.Equal(expectedMessage, json.GetProperty("message").GetString());
        Assert.Equal(
            environment == Development,
            body.Contains(ProbeExceptions.Secret, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Host.Mvc, Production)]
    [InlineData(Host.Mvc, Development)]
    [InlineData(Host.MinimalApi, Production)]
    [InlineData(Host.MinimalApi, Development)]
    [InlineData(Host.RazorPages, Production)]
    [InlineData(Host.RazorPages, Development)]
    public async Task MappedException_WithMessageAndType(Host host, string environment)
    {
        await using var app = await StartAsync(host, environment, options => options.ExceptionHandling
            .Map<ProbeDomainException>(HttpStatusCode.BadRequest)
            .Map<ProbeDuplicateException>(HttpStatusCode.Conflict, _ => "Already in use.", "DUPLICATE"));

        var (statusCode, _, json) = await ThrowAsync(app, host, "duplicate");

        Assert.Equal(HttpStatusCode.Conflict, statusCode);
        Assert.Equal("DUPLICATE", json.GetProperty("type").GetString());
        Assert.Equal("Already in use.", json.GetProperty("message").GetString());
    }

    [Fact]
    public async Task MinimalApiGroups_InheritMappings_AndKeepTheirOwn()
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.Services.AddMinimalApiConventions(options =>
                options.ExceptionHandling.Map<ProbeDomainException>(HttpStatusCode.BadRequest, "GLOBAL")),
            app =>
            {
                app.MapGroup("first")
                    .WithAspNetConventions(options => options.ExceptionHandling
                        .Map<ProbeDuplicateException>(HttpStatusCode.Conflict, "FIRST")
                        .Map<KeyNotFoundException>(HttpStatusCode.NotFound, "FIRST_KEY"))
                    .MapGet("/throw", IResult (string name) => throw ProbeExceptions.Create(name));

                app.MapGroup("second")
                    .WithAspNetConventions()
                    .MapGet("/throw-again", IResult (string name) => throw ProbeExceptions.Create(name));
            });

        async Task AssertAsync(string url, HttpStatusCode expectedStatus, string expectedType)
        {
            var (statusCode, _, json) = await GetAsync(app, url);
            Assert.Equal(expectedStatus, statusCode);
            Assert.Equal(expectedType, json.GetProperty("type").GetString());
        }

        await AssertAsync("/first/throw?name=domain", HttpStatusCode.BadRequest, "GLOBAL");
        await AssertAsync("/first/throw?name=duplicate", HttpStatusCode.Conflict, "FIRST");
        await AssertAsync("/first/throw?name=key", HttpStatusCode.NotFound, "FIRST_KEY");
        await AssertAsync("/second/throw-again?name=duplicate", HttpStatusCode.BadRequest, "GLOBAL");
        await AssertAsync("/second/throw-again?name=key", HttpStatusCode.InternalServerError, "UNEXPECTED_ERROR");
    }

    public static TheoryData<Host, string, bool, bool?> LoggingAndDetails()
    {
        var data = new TheoryData<Host, string, bool, bool?>();
        foreach (var host in Enum.GetValues<Host>())
        {
            foreach (var environment in new[] { Production, Development })
            {
                foreach (var shouldLog in new[] { true, false })
                {
                    foreach (var includeDetails in new bool?[] { null, true, false })
                    {
                        data.Add(host, environment, shouldLog, includeDetails);
                    }
                }
            }
        }

        return data;
    }

    [Theory, MemberData(nameof(LoggingAndDetails))]
    public async Task ShouldLog_AndIncludeExceptionDetails_AreIndependent(
        Host host, string environment, bool shouldLog, bool? includeDetails)
    {
        using var logs = new CapturingLoggerProvider();
        await using var app = await StartAsync(
            host,
            environment,
            options =>
            {
                options.ExceptionHandling.Mappers.Add(new ProbeDomainMapper(shouldLog));
                options.Response.ErrorResponse.IncludeExceptionDetails = includeDetails;
            },
            logs);

        var (statusCode, _, json) = await ThrowAsync(app, host, "domain");

        Assert.Equal(HttpStatusCode.Conflict, statusCode);
        Assert.Equal(shouldLog ? 1 : 0, logs.Exceptions.OfType<ProbeDomainException>().Count());

        var hasDetails = json.GetProperty("metadata").TryGetProperty("exception", out var details);
        Assert.Equal(includeDetails ?? environment == Development, hasDetails);

        if (hasDetails)
        {
            Assert.Equal(nameof(ProbeDomainException), details.GetProperty("type").GetString());
            Assert.Equal(ProbeExceptions.Secret, details.GetProperty("message").GetString());
            Assert.NotEqual(0, details.GetProperty("stackTrace").GetArrayLength());
        }
    }

    private sealed class ProbeDomainMapper : ExceptionMapper<ProbeDomainException>
    {
        private readonly bool _shouldLog;

        // Not parameterless, so assembly scanning in other tests skips it
        public ProbeDomainMapper(bool shouldLog) => _shouldLog = shouldLog;

        public override ExceptionDescriptor MapException(ProbeDomainException exception, RequestDescriptor httpContext)
            => new() { StatusCode = HttpStatusCode.Conflict, Message = "Mapped.", ShouldLog = _shouldLog };
    }

    /// <summary>Records the exceptions passed to any logger.</summary>
    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<Exception> Exceptions { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception != null)
            {
                Exceptions.Enqueue(exception);
            }
        }

        public void Dispose()
        {
        }
    }
}
