using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using AspNetConventions.Http;
using AspNetConventions.Http.Models;
using AspNetConventions.Serialization.Adapters;
using AspNetConventions.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AspNetConventions.Tests.JsonSerialization;

public sealed class KeysProbeOrder
{
    [Required]
    public string? FirstName { get; set; }

    public KeysProbeAddress? Address { get; set; }

    public List<KeysProbeLine>? Items { get; set; }

    public Dictionary<string, KeysProbeLine>? Prices { get; set; }
}

public enum KeysProbeStatus
{
    New,
    InProgress,
}

public sealed class KeysProbeAddress
{
    [Required]
    public string? ZipCode { get; set; }

    [Required]
    [JsonPropertyName("POSTAL_code")]
    public string? PostalCode { get; set; }
}

public sealed class KeysProbeLine
{
    [Range(1, 5)]
    public decimal UnitPrice { get; set; }

    [JsonPropertyName("NET_amount")]
    public decimal NetAmount { get; set; }
}

public sealed class KeysProbeUpload
{
    [Required]
    public IFormFile? MainFile { get; set; }

    [Required]
    [JsonPropertyName("ALT_text")]
    public string? AltText { get; set; }
}

[ApiController]
[Route("keys-probe")]
public sealed class KeysProbeController : ControllerBase
{
    [HttpPost("order")]
    public IActionResult Order(KeysProbeOrder order) => Ok(order);

    [HttpPost("lines")]
    public IActionResult Lines(List<KeysProbeLine> lines) => Ok(lines);

    [HttpPost("upload")]
    public IActionResult Upload([FromForm] KeysProbeUpload upload) => Ok(upload.AltText);

    // The keys are sent by the test, so any path can be checked
    [HttpPost("errors")]
    public IActionResult Errors([FromQuery] string[] keys)
    {
        ModelState.Clear();
        for (var i = 0; i < keys.Length; i++)
        {
            ModelState.AddModelError(keys[i], $"message {i}");
        }

        return ValidationProblem(ModelState);
    }

    [HttpPost("typed-errors")]
    public IActionResult TypedErrors([FromQuery] string[] keys, [FromBody] KeysProbeOrder order) => Errors(keys);

    [HttpPost("bad-request")]
    public IActionResult BadRequestErrors([FromQuery] string[] keys)
    {
        Errors(keys);
        return BadRequest(ModelState);
    }

    // The type of the base class, with members that must not change
    [HttpPost("problem")]
    public IActionResult ProblemErrors() => BadRequest(new HttpValidationProblemDetails(
        new Dictionary<string, string[]> { ["Address.ZipCode"] = ["2020-01-01T00:00:00Z"], ["Address.zip-code"] = ["b"] })
    {
        Title = "The Title",
        Detail = "The Detail",
        Extensions = { ["MyExtension"] = new Dictionary<string, int> { ["InnerKey"] = 1 } },
    });

    [HttpPost("exception")]
    public IActionResult Exception(KeysProbeAddress address)
        => throw new ValidationException(new ValidationResult("message", ["ZipCode", "PostalCode"]), null, null);

    [HttpGet("data")]
    public IActionResult Data() => Ok(new Dictionary<string, int> { ["a_b"] = 1, ["aB"] = 2 });
}

/// <summary>
/// The names of dictionary keys, with and without <see cref="JsonSerializationOptions.PreserveDictionaryKeys"/>.
/// </summary>
public class PreserveDictionaryKeysTests
{
    private sealed class LogCollector : ILoggerProvider, ILogger
    {
        public List<(string Message, Dictionary<string, object?> State)> Warnings { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning && state is IEnumerable<KeyValuePair<string, object?>> values)
            {
                Warnings.Add((formatter(state, exception), new Dictionary<string, object?>(values)));
            }
        }

        public void Dispose()
        {
        }
    }

    private static async Task<JsonElement> SendAsync(
        string path,
        bool preserve,
        string? json = null,
        CasingStyle style = CasingStyle.SnakeCase,
        Action<AspNetConventionOptions>? configure = null,
        HttpContent? content = null,
        LogCollector? logs = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        if (logs is not null)
        {
            builder.Logging.AddProvider(logs);
        }

        builder.Services.AddControllers()
            .AddApplicationPart(typeof(PreserveDictionaryKeysTests).Assembly)
            .AddAspNetConventions(options =>
            {
                options.Json.CaseStyle = style;
                options.Json.PreserveDictionaryKeys = preserve;
                configure?.Invoke(options);
            });

        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();

        using var client = new HttpClient { BaseAddress = new Uri(GetUrl(app)) };
        using var request = new HttpRequestMessage(
            path.StartsWith("data", StringComparison.Ordinal) ? HttpMethod.Get : HttpMethod.Post,
            new Uri("keys-probe/" + path, UriKind.Relative))
        {
            Content = content ?? (json is null ? null : new StringContent(json, Encoding.UTF8, "application/json")),
        };
        using var response = await client.SendAsync(request);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private static string GetUrl(WebApplication app)
    {
        var urls = new string[app.Urls.Count];
        app.Urls.CopyTo(urls, 0);
        return urls[0];
    }

    private static string[] ErrorKeys(JsonElement response)
    {
        var errors = response.TryGetProperty("errors", out var value) ? value : response.GetProperty("Errors");
        return Keys(errors[0]);
    }

    private static string[] Keys(JsonElement element)
    {
        var keys = new List<string>();
        foreach (var property in element.EnumerateObject())
        {
            keys.Add(property.Name);
        }

        return [.. keys];
    }

    private static string[] Sort(string[] keys)
    {
        Array.Sort(keys, StringComparer.Ordinal);
        return keys;
    }

    private static List<(string Message, Dictionary<string, object?> State)> GetCollisions(LogCollector logs)
        => logs.Warnings.FindAll(warning => warning.State.ContainsKey("metadataKeys"));

    private static string Query(params string[] keys)
        => "?" + string.Join('&', Array.ConvertAll(keys, key => "keys=" + Uri.EscapeDataString(key)));

    [Fact]
    public void Default_ConvertsTheKeys() => Assert.False(new JsonSerializationOptions().PreserveDictionaryKeys);

    [Theory]
    [InlineData(false, "{\"a_b\":1,\"a_b\":2}")]
    [InlineData(true, "{\"a_b\":1,\"aB\":2}")]
    public async Task DataDictionary_FollowsTheOption(bool preserve, string expected)
        => Assert.Equal(expected, (await SendAsync("data", preserve)).GetProperty("data").GetRawText());

    [Theory]
    [InlineData(false, true, "{\"in_progress\":1}")]
    [InlineData(true, true, "{\"in_progress\":1}")]
    [InlineData(false, false, "{\"in_progress\":1}")]
    [InlineData(true, false, "{\"InProgress\":1}")]
    public void EnumKeys_AreNamedLikeEnumValues(bool preserve, bool stringEnums, string expected)
    {
        var adapter = new SystemTextJsonAdapter(new JsonSerializationOptions
        {
            CaseStyle = CasingStyle.SnakeCase,
            PreserveDictionaryKeys = preserve,
            UseStringEnumConverter = stringEnums,
        });

        Assert.Equal(expected, adapter.Serialize(new Dictionary<KeysProbeStatus, int> { [KeysProbeStatus.InProgress] = 1 }));
    }

    [Theory]
    [InlineData(false, CasingStyle.SnakeCase, "{\"trace_id\":1,\"tenant_id\":2,\"my_nested\":{\"inner_key\":3},\"my_object\":{\"user_name\":4}}")]
    [InlineData(true, CasingStyle.SnakeCase, "{\"trace_id\":1,\"tenant_id\":2,\"my_nested\":{\"InnerKey\":3},\"my_object\":{\"user_name\":4}}")]
    [InlineData(false, CasingStyle.CamelCase, "{\"traceId\":1,\"tenantId\":2,\"myNested\":{\"innerKey\":3},\"myObject\":{\"userName\":4}}")]
    [InlineData(true, CasingStyle.CamelCase, "{\"traceId\":1,\"tenantId\":2,\"myNested\":{\"InnerKey\":3},\"myObject\":{\"userName\":4}}")]
    public async Task Metadata_IsAlwaysConverted_ExceptNestedDictionaries(bool preserve, CasingStyle style, string expected)
    {
        var response = await SendAsync("data", preserve, style: style, configure: options =>
            options.Response.Hooks.CustomizeMetadata = (metadata, _) =>
            {
                metadata.Clear();
                metadata[Metadata.TraceIdKey] = 1;
                metadata["TenantId"] = 2;
                metadata["MyNested"] = new Dictionary<string, int> { ["InnerKey"] = 3 };
                metadata["MyObject"] = new { UserName = 4 };
            });

        Assert.Equal(expected, response.GetProperty("metadata").GetRawText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidationErrors_ConvertEachSegment(bool preserve)
    {
        string[] keys = ["Address.ZipCode", "Items[0].UnitPrice", "Prices[US]", "Map['A.B'].UnitPrice", "[2].UnitPrice", "Bad[Key", "_"];

        Assert.Equal(
            new[] { "[2].unit_price", "_", "address.zip_code", "bad[Key", "items[0].unit_price", "map['A.B'].unit_price", "prices[US]" },
            Sort(ErrorKeys(await SendAsync("errors" + Query(keys), preserve))));
    }

    [Theory]
    [InlineData(CasingStyle.CamelCase, "address.zipCode")]
    [InlineData(CasingStyle.KebabCase, "address.zip-code")]
    [InlineData(CasingStyle.PascalCase, "Address.ZipCode")]
    public async Task ValidationErrors_UseTheCasingStyle(CasingStyle style, string expected)
    {
        var response = await SendAsync("errors" + Query("Address.ZipCode"), preserve: true, style: style);

        Assert.Equal(expected, Assert.Single(ErrorKeys(response)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidationErrors_OfABody_UseTheNamesOfItsJson(bool preserve)
    {
        var order = await SendAsync("order", preserve, "{\"address\":{},\"items\":[{}],\"prices\":{\"US\":{}}}");
        var lines = await SendAsync("lines", preserve, "[{}]");

        // MVC validates a dictionary as a list of pairs, so it reports the index instead of the key
        Assert.Equal(
            new[] { "address.POSTAL_code", "address.zip_code", "first_name", "items[0].unit_price", "prices[0].value.unit_price" },
            Sort(ErrorKeys(order)));
        Assert.Equal(new[] { "[0].unit_price" }, ErrorKeys(lines));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidationErrors_UseExplicitNamesOfListsAndDictionaries(bool preserve)
    {
        string[] keys = ["Items[0].NetAmount", "Prices[US].NetAmount", "Prices[0].Value.NetAmount", "Items[0].NET_amount", "NetAmount"];

        Assert.Equal(
            new[] { "items[0].NET_amount", "net_amount", "prices[0].value.NET_amount", "prices[US].NET_amount" },
            Sort(ErrorKeys(await SendAsync("typed-errors" + Query(keys), preserve, "{\"first_name\":\"a\"}"))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidationErrors_OfAMalformedBody_KeepTheNamesOfTheJson(bool preserve)
    {
        var response = await SendAsync("order", preserve, "{\"first_name\":\"a\",\"prices\":{\"US\":{\"NET_amount\":\"x\"}}}");

        Assert.Contains("$.prices.US.NET_amount", ErrorKeys(response));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidationErrors_OfAForm_UseTheExplicitName(bool preserve)
    {
        using var form = new MultipartFormDataContent { { new StringContent("x"), "other" } };

        Assert.Equal(
            new[] { "ALT_text", "main_file" },
            Sort(ErrorKeys(await SendAsync("upload", preserve, content: form))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidationErrors_WithTheSameName_AreMerged(bool preserve)
    {
        var response = await SendAsync("errors" + Query("FirstName", "LastName", "first-name", "first_name"), preserve);

        var errors = response.GetProperty("errors")[0];

        Assert.Equal(new[] { "first_name", "last_name" }, Sort(ErrorKeys(response)));
        Assert.Equal("[\"message 0\",\"message 2\",\"message 3\"]", errors.GetProperty("first_name").GetRawText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidationException_UsesTheNamesOfTheBody(bool preserve)
        => Assert.Equal(
            new[] { "zip_code", "POSTAL_code" },
            ErrorKeys(await SendAsync("exception", preserve, "{\"zip_code\":\"a\",\"POSTAL_code\":\"b\"}")));

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ModelStateErrors_AreConverted_WithAndWithoutWrapping(bool preserve, bool wrap)
    {
        string[] expected = ["address.zip_code", "first_name", "items[0].unit_price"];
        var query = Query("FirstName", "Address.ZipCode", "Items[0].UnitPrice");

        var problem = await SendAsync("errors" + query, preserve, configure: options => options.Response.IsEnabled = wrap);
        var badRequest = await SendAsync("bad-request" + query, preserve, configure: options => options.Response.IsEnabled = wrap);

        Assert.Equal(expected, Sort(wrap ? ErrorKeys(problem) : Keys(problem.GetProperty("errors"))));
        Assert.Equal(expected, Sort(wrap ? ErrorKeys(badRequest) : Keys(badRequest)));
    }

    [Fact]
    public async Task UnwrappedErrors_UseTheSameNamesAsWrappedOnes_WhenKeysArePreserved()
    {
        const string body = "{\"address\":{},\"items\":[{}]}";

        var wrapped = await SendAsync("order", preserve: true, body);
        var unwrapped = await SendAsync("order", preserve: true, body, configure: options => options.Response.IsEnabled = false);

        Assert.Equal(new[] { "address.POSTAL_code", "address.zip_code", "first_name", "items[0].unit_price" }, Sort(ErrorKeys(wrapped)));
        Assert.Equal(Sort(ErrorKeys(wrapped)), Sort(Keys(unwrapped.GetProperty("errors"))));
    }

    [Fact]
    public async Task UnwrappedProblem_OnlyChangesTheErrorKeys()
    {
        var problem = await SendAsync("problem", preserve: true, configure: options => options.Response.IsEnabled = false);

        // The messages of keys with the same name are merged, and not parsed as dates
        Assert.Equal("{\"address.zip_code\":[\"2020-01-01T00:00:00Z\",\"b\"]}", problem.GetProperty("errors").GetRawText());
        Assert.Equal("The Title", problem.GetProperty("title").GetString());
        Assert.Equal("The Detail", problem.GetProperty("detail").GetString());
        Assert.Equal("{\"InnerKey\":1}", problem.GetProperty("MyExtension").GetRawText());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MetadataCollision_IsLogged_AndKeepsTheEntries(bool preserve)
    {
        using var logs = new LogCollector();

        var response = await SendAsync("data", preserve, logs: logs, configure: options =>
            options.Response.Hooks.CustomizeMetadata = (metadata, _) =>
            {
                metadata["TenantId"] = "secret-1";
                metadata["tenant_id"] = "secret-2";
                metadata["Nested"] = new Dictionary<string, int> { ["a_b"] = 1, ["aB"] = 2 };
            });

        var (message, state) = Assert.Single(GetCollisions(logs));
        Assert.Equal(new[] { "TenantId", "tenant_id" }, Assert.IsType<string[]>(state["metadataKeys"]));
        Assert.Equal("tenant_id", state["jsonName"]);
        Assert.DoesNotContain("secret", message, StringComparison.Ordinal);
        Assert.Contains("\"tenant_id\":\"secret-1\",\"tenant_id\":\"secret-2\"", response.GetProperty("metadata").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MetadataWithoutCollision_IsNotLogged()
    {
        using var logs = new LogCollector();

        await SendAsync("data", preserve: false, logs: logs, configure: options =>
            options.Response.Hooks.CustomizeMetadata = (metadata, _) => metadata["TenantId"] = 1);

        Assert.Empty(GetCollisions(logs));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MetadataAndValidationErrors_DoNotDependOnTheDictionaryKeyPolicy(bool withPolicy)
    {
        var adapter = new SystemTextJsonAdapter(
            new JsonSerializationOptions { CaseStyle = CasingStyle.SnakeCase },
            options => options.DictionaryKeyPolicy = withPolicy ? JsonNamingPolicy.KebabCaseUpper : null);

        Assert.Equal("{\"trace_id\":1}", adapter.Serialize(new Metadata { [Metadata.TraceIdKey] = 1 }));
        Assert.Equal("{\"zip_code\":[\"a\"]}", adapter.Serialize(new ValidationErrors { ["ZipCode"] = ["a"] }));
        Assert.Equal("{\"\":[\"a\"]}", adapter.Serialize(new ValidationErrors { [""] = ["a"] }));
        Assert.Equal(new[] { "a" }, adapter.Deserialize<ValidationErrors>("{\"zip_code\":[\"a\"]}")!["zip_code"]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task MinimalApi_ConvertsUnwrappedErrors(bool preserve, bool problemDetailsService)
    {
        await using var app = await StartMinimalAsync(preserve, problemDetailsService, app =>
        {
            Delegate handler = ([FromBody] KeysProbeOrder order) => TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["Address.ZipCode"] = ["2020-01-01T00:00:00Z"], ["Address.zip-code"] = ["b"], ["Address.PostalCode"] = ["c"], ["Prices[US]"] = ["d"] },
                detail: "The Detail",
                extensions: new Dictionary<string, object?> { ["MyExtension"] = new Dictionary<string, int> { ["InnerKey"] = 1 } });
            app.MapPost("/outside", handler);
            app.MapGroup("group").WithAspNetConventions().MapPost("/raw", ([FromBody] KeysProbeOrder order) =>
                new HttpValidationProblemDetails(new Dictionary<string, string[]> { ["Address.PostalCode"] = ["c"] }));
        });

        // Passes the automatic validation, so the handler runs
        const string ValidOrder = "{\"first_name\":\"a\"}";
        var outside = await PostAsync(app, "outside", ValidOrder);
        var raw = await PostAsync(app, "group/raw", ValidOrder);

        Assert.Equal("The Detail", outside.GetProperty("detail").GetString());
        if (preserve)
        {
            Assert.Equal(
                "{\"address.zip_code\":[\"2020-01-01T00:00:00Z\",\"b\"],\"address.POSTAL_code\":[\"c\"],\"prices[US]\":[\"d\"]}",
                outside.GetProperty("errors").GetRawText());
            Assert.Equal("{\"InnerKey\":1}", outside.GetProperty("MyExtension").GetRawText());
            Assert.Equal(new[] { "address.POSTAL_code" }, Keys(raw.GetProperty("errors")));
        }
        else
        {
            Assert.Equal(new[] { "address.postal_code" }, Keys(raw.GetProperty("errors")));
        }
    }

#if NET10_0_OR_GREATER
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task MinimalApi_ConvertsAutomaticValidationErrors(bool preserve, bool problemDetailsService)
    {
        await using var app = await StartMinimalAsync(preserve, problemDetailsService, app =>
        {
            var group = app.MapGroup("group").WithAspNetConventions();
            group.MapPost("/body", ([FromBody] KeysProbeOrder order) => "ok");
            group.MapPost("/query", ([Range(1, 2)] int pageSize) => "ok");
        });

        var body = await PostAsync(app, "group/body", "{\"address\":{},\"items\":[{}]}");
        var query = await PostAsync(app, "group/query?page-size=9&pageSize=9", "{}");

        var postalCode = preserve ? "address.POSTAL_code" : "address.postal_code";
        Assert.Equal(new[] { postalCode, "address.zip_code", "first_name", "items[0].unit_price" }, Sort(Keys(body.GetProperty("errors"))));
        Assert.Equal(new[] { "page_size" }, Keys(query.GetProperty("errors")));
    }
#endif

    private static Task<WebApplication> StartMinimalAsync(bool preserve, bool problemDetailsService, Action<WebApplication> map)
        => TestApp.StartAsync(
            builder =>
            {
#if NET10_0_OR_GREATER
                builder.Services.AddValidation();
#endif
                builder.Services.AddMinimalApiConventions(options =>
                {
                    options.Json.CaseStyle = CasingStyle.SnakeCase;
                    options.Json.PreserveDictionaryKeys = preserve;
                });

                // After the conventions, so its own type resolver is added last
                if (problemDetailsService)
                {
                    builder.Services.AddProblemDetails();
                }
            },
            map);

    private static async Task<JsonElement> PostAsync(WebApplication app, string path, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await app.GetTestClient().PostAsync(new Uri(path, UriKind.Relative), content);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MinimalApi_FollowsTheSameRules(bool preserve)
    {
        using var logs = new LogCollector();
        await using var app = await TestApp.StartAsync(
            builder =>
            {
                builder.Logging.AddProvider(logs);
                builder.Services.AddMinimalApiConventions(options =>
                {
                    options.Json.CaseStyle = CasingStyle.SnakeCase;
                    options.Json.PreserveDictionaryKeys = preserve;
                    options.Response.Hooks.CustomizeMetadata = (metadata, _) =>
                    {
                        metadata["TenantId"] = 1;
                        metadata["tenant_id"] = 2;
                    };
                });
            },
            app =>
            {
                var group = app.MapGroup("api").WithAspNetConventions();
                group.MapGet("/data", () => ApiResults.Ok(new Dictionary<string, int> { ["InnerKey"] = 1 }));
                group.MapPost("/invalid", ([FromBody] KeysProbeOrder order) => Results.ValidationProblem(
                    new Dictionary<string, string[]> { ["FirstName"] = ["a"], ["Address.PostalCode"] = ["b"] }));
                group.MapPost("/throw", IResult ([FromBody] KeysProbeAddress address) =>
                    throw new ValidationException(new ValidationResult("message", ["PostalCode"]), null, null));
            },
            useKestrel: true);

        using var client = new HttpClient { BaseAddress = new Uri(GetUrl(app)) };
        async Task<string> Send(HttpMethod method, string path)
        {
            using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
            if (method == HttpMethod.Post)
            {
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            }

            using var response = await client.SendAsync(request);
            return await response.Content.ReadAsStringAsync();
        }

        Assert.Contains(preserve ? "\"data\":{\"InnerKey\":1}" : "\"data\":{\"inner_key\":1}", await Send(HttpMethod.Get, "api/data"), StringComparison.Ordinal);
        Assert.NotEmpty(GetCollisions(logs));
        Assert.Contains("{\"first_name\":[\"a\"],\"address.POSTAL_code\":[\"b\"]}", await Send(HttpMethod.Post, "api/invalid"), StringComparison.Ordinal);
        Assert.Contains("{\"POSTAL_code\":[\"message\"]}", await Send(HttpMethod.Post, "api/throw"), StringComparison.Ordinal);
    }
}
