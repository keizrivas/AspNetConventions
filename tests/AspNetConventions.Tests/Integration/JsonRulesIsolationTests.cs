using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Core.Enums;
using AspNetConventions.Http;
using AspNetConventions.Serialization.Adapters;
using AspNetConventions.Serialization.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// JSON type rules must apply whatever other casing styles are used in the same process.
/// </summary>
public class JsonRulesIsolationTests
{
    private const string MvcUrl = "/rules-probe";
    private const string MinimalUrl = "/minimal/account";

    private static int _accountTypes;

    /// <summary>
    /// The MVC casing, the Minimal API casing, and whether MVC receives the first request.
    /// </summary>
    public static TheoryData<CasingStyle, CasingStyle, bool> Cases => new()
    {
        { CasingStyle.SnakeCase, CasingStyle.CamelCase, true },
        { CasingStyle.SnakeCase, CasingStyle.CamelCase, false },
        { CasingStyle.CamelCase, CasingStyle.SnakeCase, true },
        { CasingStyle.CamelCase, CasingStyle.SnakeCase, false },
    };

    /// <summary>
    /// Creates an account of a type that nothing has serialized yet in this process, so tests don't affect each other.
    /// </summary>
    private static RulesProbeAccount CreateAccount()
    {
        var argument = typeof(int);
        for (var i = Interlocked.Increment(ref _accountTypes); i > 0; i--)
        {
            argument = argument.MakeArrayType();
        }

        return (RulesProbeAccount)Activator.CreateInstance(typeof(RulesProbeAccount<>).MakeGenericType(argument))!;
    }

    private static Task<WebApplication> StartAsync(
        RulesProbeAccount account,
        CasingStyle mvc,
        CasingStyle minimal,
        Action<IJsonTypesConfigurationBuilder> rules)
        => TestApp.StartAsync(
            builder =>
            {
                builder.Services.AddSingleton(account);
                builder.AddControllersWithConventions(options =>
                {
                    options.Json.CaseStyle = mvc;
                    options.Json.ConfigureTypes = rules;
                });
                builder.Services.AddMinimalApiConventions(options =>
                {
                    options.Json.CaseStyle = minimal;
                    options.Json.ConfigureTypes = rules;
                });
            },
            app =>
            {
                app.MapControllers();
                app.MapGroup("minimal").WithAspNetConventions().MapGet("/account", () => ApiResults.Ok<object>(account));
            });

    /// <summary>
    /// Gets the account from MVC and from the Minimal API of one application.
    /// </summary>
    private static async Task<(string Mvc, string Minimal)> GetBothAsync(
        CasingStyle mvc,
        CasingStyle minimal,
        bool mvcFirst,
        Action<IJsonTypesConfigurationBuilder> rules)
    {
        await using var app = await StartAsync(CreateAccount(), mvc, minimal, rules);

        var first = await app.GetAsync(mvcFirst ? MvcUrl : MinimalUrl);
        var second = await app.GetAsync(mvcFirst ? MinimalUrl : MvcUrl);
        var bodies = mvcFirst ? (Mvc: first, Minimal: second) : (Mvc: second, Minimal: first);

        // Each endpoint keeps its own casing
        Assert.Contains(UserName(mvc), bodies.Mvc, StringComparison.Ordinal);
        Assert.Contains(UserName(minimal), bodies.Minimal, StringComparison.Ordinal);

        return bodies;
    }

    private static string UserName(CasingStyle style)
        => style == CasingStyle.SnakeCase ? "\"user_name\":\"the-user\"" : "\"userName\":\"the-user\"";

    private static void AssertSortKeyIsFirst(string body)
        => Assert.True(
            body.IndexOf("the-key", StringComparison.Ordinal) < body.IndexOf("the-user", StringComparison.Ordinal),
            $"SortKey is not first: {body}");

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Ignore_AppliesToMvcAndMinimalApis(CasingStyle mvc, CasingStyle minimal, bool mvcFirst)
    {
        var bodies = await GetBothAsync(mvc, minimal, mvcFirst,
            cfg => cfg.Type<RulesProbeAccount>(t => t.Property(x => x.PasswordHash).Ignore()));

        Assert.DoesNotContain("the-hash", bodies.Mvc, StringComparison.Ordinal);
        Assert.DoesNotContain("the-hash", bodies.Minimal, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task IgnorePropertyName_AppliesToMvcAndMinimalApis(CasingStyle mvc, CasingStyle minimal, bool mvcFirst)
    {
        var bodies = await GetBothAsync(mvc, minimal, mvcFirst,
            cfg => cfg.IgnorePropertyName(nameof(RulesProbeAccount.InternalNotes)));

        Assert.DoesNotContain("the-notes", bodies.Mvc, StringComparison.Ordinal);
        Assert.DoesNotContain("the-notes", bodies.Minimal, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Name_AppliesToMvcAndMinimalApis(CasingStyle mvc, CasingStyle minimal, bool mvcFirst)
    {
        var bodies = await GetBothAsync(mvc, minimal, mvcFirst,
            cfg => cfg.Type<RulesProbeAccount>(t => t.Property(x => x.DisplayName).Name("nick")));

        Assert.Contains("\"nick\":\"the-display\"", bodies.Mvc, StringComparison.Ordinal);
        Assert.Contains("\"nick\":\"the-display\"", bodies.Minimal, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Order_AppliesToMvcAndMinimalApis(CasingStyle mvc, CasingStyle minimal, bool mvcFirst)
    {
        var bodies = await GetBothAsync(mvc, minimal, mvcFirst,
            cfg => cfg.Type<RulesProbeAccount>(t => t.Property(x => x.SortKey).Order(-1)));

        AssertSortKeyIsFirst(bodies.Mvc);
        AssertSortKeyIsFirst(bodies.Minimal);
    }

    [Theory]
    [InlineData(CasingStyle.SnakeCase, CasingStyle.CamelCase)]
    [InlineData(CasingStyle.CamelCase, CasingStyle.SnakeCase)]
    public async Task TwoApps_EachApplyTheirOwnRules(CasingStyle firstStyle, CasingStyle secondStyle)
    {
        var account = CreateAccount();
        await using var first = await StartAsync(account, firstStyle, firstStyle,
            cfg => cfg.Type<RulesProbeAccount>(t => t.Property(x => x.PasswordHash).Ignore()));
        await using var second = await StartAsync(account, secondStyle, secondStyle,
            cfg => cfg.Type<RulesProbeAccount>(t => t.Property(x => x.InternalNotes).Ignore()));

        foreach (var url in new[] { MvcUrl, MinimalUrl })
        {
            var firstBody = await first.GetAsync(url);
            var secondBody = await second.GetAsync(url);

            Assert.Contains(UserName(firstStyle), firstBody, StringComparison.Ordinal);
            Assert.DoesNotContain("the-hash", firstBody, StringComparison.Ordinal);
            Assert.Contains("the-notes", firstBody, StringComparison.Ordinal);

            Assert.Contains(UserName(secondStyle), secondBody, StringComparison.Ordinal);
            Assert.DoesNotContain("the-notes", secondBody, StringComparison.Ordinal);
            Assert.Contains("the-hash", secondBody, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void CustomCaseConverters_OfTheSameClass_DoNotShareNames()
    {
        var account = CreateAccount();

        foreach (var prefix in new[] { "a_", "b_" })
        {
            var adapter = new SystemTextJsonAdapter(new JsonSerializationOptions
            {
                CaseConverter = new PrefixConverter(prefix),
                ConfigureTypes = cfg => cfg.Type<RulesProbeAccount>(t => t.Property(x => x.PasswordHash).Ignore()),
            });

            var json = adapter.Serialize<object>(account);

            Assert.Contains($"\"{prefix}UserName\"", json, StringComparison.Ordinal);
            Assert.DoesNotContain("the-hash", json, StringComparison.Ordinal);
        }
    }

    private sealed class PrefixConverter(string prefix) : ICaseConverter
    {
        public string Convert(string value) => prefix + value;
    }
}
