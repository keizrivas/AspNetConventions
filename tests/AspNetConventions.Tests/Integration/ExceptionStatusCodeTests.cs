using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AspNetConventions.Configuration.Options;
using AspNetConventions.ExceptionHandling.Mappers;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Http.Services;
using Xunit;
using static AspNetConventions.Tests.Integration.ExceptionMappingIntegrationTests;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// Tests for the status codes an exception can be mapped to.
/// </summary>
/// <remarks>
/// They run on Kestrel: unlike the test server, it enforces the HTTP rules for the responses without a body, and its
/// behavior depends on the framework and the hosting model.
/// </remarks>
public class ExceptionStatusCodeTests
{
    private const string Production = "Production";

    public enum Source
    {
        Map,
        ClassMapper,
        AfterMappingHook,
        AfterMappingHookNewDescriptor,
    }

    private static readonly int[] _statusCodes = [200, 204, 205, 304, 404, 1000];

    private static bool IsRejected(int statusCode) => statusCode is 204 or 205 or 304 or 1000;

    public static TheoryData<Host, Source, int> ServedStatusCodes()
    {
        var data = new TheoryData<Host, Source, int>();
        foreach (var host in Enum.GetValues<Host>())
        {
            foreach (var source in Enum.GetValues<Source>())
            {
                foreach (var statusCode in _statusCodes)
                {
                    // Rejected by Map at startup
                    if (source != Source.Map || !IsRejected(statusCode))
                    {
                        data.Add(host, source, statusCode);
                    }
                }
            }
        }

        return data;
    }

    public static TheoryData<Host, int> RejectedStatusCodes()
    {
        var data = new TheoryData<Host, int>();
        foreach (var host in Enum.GetValues<Host>())
        {
            foreach (var statusCode in _statusCodes.Where(IsRejected))
            {
                data.Add(host, statusCode);
            }
        }

        return data;
    }

    private static void Configure(AspNetConventionOptions options, Source source, HttpStatusCode statusCode)
    {
        var handling = options.ExceptionHandling;
        switch (source)
        {
            case Source.Map:
                handling.Map<ProbeDomainException>(statusCode, "MAPPED");
                break;
            case Source.ClassMapper:
                handling.Mappers.Add(new StatusCodeMapper(statusCode));
                break;
            case Source.AfterMappingHook:
                handling.Hooks.AfterMappingAsync = (descriptor, _, _) =>
                {
                    descriptor.StatusCode = statusCode;
                    descriptor.Type = "MAPPED";
                    return Task.FromResult(descriptor);
                };
                break;
            default:
                handling.Hooks.AfterMappingAsync = (_, _, _) => Task.FromResult(
                    new ExceptionDescriptor { StatusCode = statusCode, Type = "MAPPED" });
                break;
        }
    }

    [Theory, MemberData(nameof(ServedStatusCodes))]
    public async Task ExceptionResponse_AlwaysHasAFailureBody(Host host, Source source, int statusCode)
    {
        using var logs = new CapturingLoggerProvider();
        await using var app = await StartAsync(
            host,
            Production,
            options => Configure(options, source, (HttpStatusCode)statusCode),
            logs,
            useKestrel: true);

        using var client = new HttpClient
        {
            BaseAddress = new Uri(app.Urls.First()),
            Timeout = TimeSpan.FromSeconds(10),
        };
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        var url = new Uri(
            host == Host.RazorPages ? "/probe-throw?handler=Named&name=domain" : "/mapping-probe?name=domain",
            UriKind.Relative);

        // Twice, so a response that breaks the connection affects the next one
        for (var i = 0; i < 2; i++)
        {
            using var response = await client.GetAsync(url);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

            var expectedStatusCode = IsRejected(statusCode) ? 500 : statusCode;
            Assert.Equal(expectedStatusCode, (int)response.StatusCode);
            Assert.Equal("failure", json.RootElement.GetProperty("status").GetString());
            Assert.Equal(expectedStatusCode, json.RootElement.GetProperty("statusCode").GetInt32());
            Assert.Equal(
                IsRejected(statusCode) ? "UNEXPECTED_ERROR" : "MAPPED",
                json.RootElement.GetProperty("type").GetString());
            Assert.Equal(JsonValueKind.Array, json.RootElement.GetProperty("errors").ValueKind);
        }

        // Only the original exception is logged: the server reported no error of its own
        Assert.Equal(2, logs.Exceptions.Count);
        Assert.All(logs.Exceptions, exception => Assert.IsType<ProbeDomainException>(exception));

        var rejections = logs.Warnings.Where(warning => warning.Contains("rejected", StringComparison.Ordinal)).ToList();
        Assert.Equal(IsRejected(statusCode) ? 2 : 0, rejections.Count);
        Assert.All(rejections, warning =>
        {
            Assert.Contains(nameof(ProbeDomainException), warning, StringComparison.Ordinal);
            Assert.Contains($"StatusCode={statusCode},", warning, StringComparison.Ordinal);
        });
    }

    [Theory, MemberData(nameof(RejectedStatusCodes))]
    public async Task Map_WithARejectedStatusCode_FailsAtStartup(Host host, int statusCode)
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => StartAsync(
            host,
            Production,
            options => options.ExceptionHandling.Map<ProbeDomainException>((HttpStatusCode)statusCode),
            useKestrel: true));

        Assert.Contains("Map<ProbeDomainException>()", exception.Message, StringComparison.Ordinal);
    }

    [Theory, MemberData(nameof(RejectedStatusCodes))]
    public async Task DefaultStatusCode_WithARejectedStatusCode_FailsAtStartup(Host host, int statusCode)
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => StartAsync(
            host,
            Production,
            options => options.Response.ErrorResponse.DefaultStatusCode = (HttpStatusCode)statusCode,
            useKestrel: true));

        Assert.Contains("DefaultStatusCode", exception.Message, StringComparison.Ordinal);
    }

    private sealed class StatusCodeMapper(HttpStatusCode statusCode) : ExceptionMapper<ProbeDomainException>
    {
        public override ExceptionDescriptor MapException(ProbeDomainException exception, RequestDescriptor httpContext)
            => new() { StatusCode = statusCode, Type = "MAPPED" };
    }
}
