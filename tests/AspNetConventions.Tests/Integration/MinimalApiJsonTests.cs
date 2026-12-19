using System.Net;
using System.Text;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using AspNetConventions.Core.Enums.Json;
using AspNetConventions.Http;
using AspNetConventions.Serialization.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// Minimal API JSON options are application-wide: one set reads request bodies and writes
/// responses (successful and error) for every Minimal API endpoint.
/// </summary>
public class MinimalApiJsonTests
{
    public sealed class EchoRequest
    {
        public string FullName { get; set; } = string.Empty;

        public int AgeInYears { get; set; }
    }

    private static async Task<WebApplication> StartAsync(Action<WebApplication> configureApp)
    {
        return await TestApp.StartAsync(configureServices: null, configureApp);
    }

    private static StringContent Json(string json)
    {
        return new StringContent(json, Encoding.UTF8, "application/json");
    }

    private static void MapEcho(RouteGroupBuilder group)
    {
        group.MapPost("/Echo", ([FromBody] EchoRequest request) => ApiResults.Ok(request));
    }

    [Fact]
    public async Task RequestBody_UsesTheGroupCasing()
    {
        await using var app = await StartAsync(app =>
        {
            var api = app.UseAspNetConventions("api", options => options.Json.CaseStyle = CasingStyle.SnakeCase);
            MapEcho(api);
        });

        var response = await app.GetTestClient().PostAsync(
            new Uri("/api/echo", UriKind.Relative),
            Json("""{"full_name":"Ada","age_in_years":36}"""));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"full_name\":\"Ada\"", body, StringComparison.Ordinal);
        Assert.Contains("\"age_in_years\":36", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupsWithTheSameJsonSettings_Start()
    {
        await using var app = await StartAsync(app =>
        {
            MapEcho(app.UseAspNetConventions("v1", options => options.Json.CaseStyle = CasingStyle.SnakeCase));
            MapEcho(app.UseAspNetConventions("v2", options => options.Json.CaseStyle = CasingStyle.SnakeCase));
        });

        var response = await app.GetTestClient().PostAsync(
            new Uri("/v2/echo", UriKind.Relative),
            Json("""{"full_name":"Ada","age_in_years":36}"""));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("\"full_name\":\"Ada\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupsWithDifferentJsonSettings_FailAtStartup()
    {
        var exception = await Record.ExceptionAsync(async () =>
        {
            await using var app = await StartAsync(app =>
            {
                MapEcho(app.UseAspNetConventions("v1", options => options.Json.CaseStyle = CasingStyle.SnakeCase));
                MapEcho(app.UseAspNetConventions("v2", options => options.Json.CaseStyle = CasingStyle.CamelCase));
            });
        });

        var invalidOperation = Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains("'v2'", invalidOperation.Message, StringComparison.Ordinal);
        Assert.Contains("'v1'", invalidOperation.Message, StringComparison.Ordinal);
        Assert.Contains("options.Json.IsEnabled = false", invalidOperation.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupWithJsonDisabled_UsesTheApplicationWideSettings()
    {
        await using var app = await StartAsync(app =>
        {
            MapEcho(app.UseAspNetConventions("v1", options => options.Json.CaseStyle = CasingStyle.SnakeCase));
            MapEcho(app.UseAspNetConventions("v2", options => options.Json.IsEnabled = false));
        });

        var response = await app.GetTestClient().PostAsync(
            new Uri("/v2/echo", UriKind.Relative),
            Json("""{"full_name":"Ada","age_in_years":36}"""));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"full_name\":\"Ada\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ErrorResponses_UseTheSameSettingsAsSuccessfulResponses()
    {
        await using var app = await StartAsync(app =>
        {
            MapEcho(app.UseAspNetConventions("v1", options => options.Json.CaseStyle = CasingStyle.SnakeCase));

            // This group's own (default camelCase) JSON options are not applied; its errors must
            // still come out in the application-wide snake_case, like its successful responses.
            var v2 = app.UseAspNetConventions("v2", options => options.Json.IsEnabled = false);
            v2.MapGet("/Throw", IResult () => throw new BadImageFormatException("Nothing maps this."));
            v2.MapGet("/Ok", () => ApiResults.Ok(new EchoRequest { FullName = "Ada" }));
        });

        var client = app.GetTestClient();
        var success = await client.GetStringAsync(new Uri("/v2/ok", UriKind.Relative));
        var error = await client.GetAsync(new Uri("/v2/throw", UriKind.Relative));
        var errorBody = await error.Content.ReadAsStringAsync();

        Assert.Contains("\"status_code\"", success, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
        Assert.Contains("\"status_code\"", errorBody, StringComparison.Ordinal);
        Assert.DoesNotContain("\"statusCode\"", errorBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MvcJson_StaysSeparateFromMinimalApiJson()
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(options => options.Json.CaseStyle = CasingStyle.SnakeCase),
            app =>
            {
                app.MapControllers();
                MapEcho(app.UseAspNetConventions("minimal", options => options.Json.CaseStyle = CasingStyle.CamelCase));
            });

        var response = await app.GetTestClient().PostAsync(
            new Uri("/minimal/echo", UriKind.Relative),
            Json("""{"fullName":"Ada","ageInYears":36}"""));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"fullName\":\"Ada\"", body, StringComparison.Ordinal);
        Assert.Contains("\"statusCode\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public void CompareSettings_SeparatesDelegateDifferencesFromSettingDifferences()
    {
        Action<IJsonTypesConfigurationBuilder> shared = _ => { };

        var first = new JsonSerializationOptions { ConfigureTypes = shared };
        var sameDelegate = new JsonSerializationOptions { ConfigureTypes = shared };
        var otherDelegate = new JsonSerializationOptions { ConfigureTypes = _ => { } };
        var otherSetting = new JsonSerializationOptions { ConfigureTypes = shared, CaseStyle = CasingStyle.SnakeCase };
        var both = new JsonSerializationOptions { ConfigureTypes = _ => { }, WriteIndented = true };

        Assert.Equal(JsonSettingsComparison.Same, first.CompareSettings(sameDelegate));
        Assert.Equal(JsonSettingsComparison.DelegatesDiffer, first.CompareSettings(otherDelegate));
        Assert.Equal(JsonSettingsComparison.SettingsDiffer, first.CompareSettings(otherSetting));
        Assert.Equal(JsonSettingsComparison.SettingsDiffer, first.CompareSettings(both));
        Assert.Equal(JsonSettingsComparison.Same, new JsonSerializationOptions().CompareSettings(new JsonSerializationOptions()));
    }

    [Fact]
    public async Task GroupsWithDifferentDelegatesOnly_LogWarning_AndKeepTheFirstGroupsJson()
    {
        var logs = new ListLoggerProvider();

        await using var app = await TestApp.StartAsync(
            builder => builder.Logging.AddProvider(logs),
            app =>
            {
                MapEcho(app.UseAspNetConventions("v1", options =>
                {
                    options.Json.CaseStyle = CasingStyle.SnakeCase;
                    options.Json.ConfigureTypes = cfg => cfg.Type<EchoRequest>(t => t.Property(x => x.FullName).Name("name"));
                }));
                MapEcho(app.UseAspNetConventions("v2", options =>
                {
                    options.Json.CaseStyle = CasingStyle.SnakeCase;
                    options.Json.ConfigureTypes = cfg => cfg.Type<EchoRequest>(t => t.Property(x => x.FullName).Name("full"));
                }));
            });

        var warning = Assert.Single(logs.Messages, message => message.Level == LogLevel.Warning);
        Assert.Contains("'v2'", warning.Text, StringComparison.Ordinal);
        Assert.Contains("'v1'", warning.Text, StringComparison.Ordinal);

        // The first group's rules apply to both groups
        var response = await app.GetTestClient().PostAsync(
            new Uri("/v2/echo", UriKind.Relative),
            Json("""{"name":"Ada","age_in_years":36}"""));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("\"name\":\"Ada\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupsWithDifferentDelegatesAndSettings_FailAtStartup()
    {
        var exception = await Record.ExceptionAsync(async () =>
        {
            await using var app = await StartAsync(app =>
            {
                MapEcho(app.UseAspNetConventions("v1", options => options.Json.ConfigureTypes = _ => { }));
                MapEcho(app.UseAspNetConventions("v2", options =>
                {
                    options.Json.ConfigureTypes = _ => { };
                    options.Json.NumberHandling = NumberHandling.AllowReadingFromString;
                }));
            });
        });

        Assert.IsType<InvalidOperationException>(exception);
    }

    private sealed class ListLoggerProvider : ILoggerProvider
    {
        public List<(LogLevel Level, string Text)> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => new ListLogger(Messages);

        public void Dispose()
        {
        }

        private sealed class ListLogger(List<(LogLevel Level, string Text)> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                lock (messages)
                {
                    messages.Add((logLevel, formatter(state, exception)));
                }
            }
        }
    }
}
