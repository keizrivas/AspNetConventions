using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using AspNetConventions.Core.Enums.Json;
using AspNetConventions.Core.Hooks;
using AspNetConventions.Http.Models;
using AspNetConventions.Serialization.Adapters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace AspNetConventions.Tests.JsonSerialization;

/// <summary>
/// How the global options, the hooks and the type rules work together.
/// </summary>
public class JsonOptionsBehaviorTests
{
    public class Account
    {
        public string? Nickname { get; set; }

        public string Password { get; set; } = "the-password";

        public int Visits { get; set; }
    }

    public class WithAttributes
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Hidden { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public string? Shown { get; set; }
    }

    public class Event
    {
        public DateTimeOffset? EndedAt { get; set; }
    }

    public class WithMembers
    {
        public string PublicField = "the-field";

        [JsonInclude]
        internal string InternalProperty { get; set; } = "the-internal";
    }

    private static string Serialize(object value, Action<JsonSerializationOptions> configure)
    {
        var options = new JsonSerializationOptions();
        configure(options);
        return new SystemTextJsonAdapter(options).Serialize(value);
    }

    private static JsonSerializerOptions GetMvcOptions(
        Action<JsonSerializerOptions> adapter,
        Action<JsonSerializerOptions>? application = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var mvc = services.AddControllers();
        if (application is not null)
        {
            mvc.AddJsonOptions(options => application(options.JsonSerializerOptions));
        }

        mvc.AddAspNetConventions(options =>
            options.Json.ConfigureAdapter<SystemTextJsonAdapter, JsonSerializerOptions>(adapter));

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>>().Value.JsonSerializerOptions;
    }

    [Fact]
    public void IgnoreType_DoesNotCancelAnIgnoredProperty()
    {
        var byRule = Serialize(new Account(), o => o.ConfigureTypes = cfg => cfg
            .IgnoreType<string>(IgnoreCondition.WhenWritingNull)
            .Type<Account>(t => t.Property(x => x.Password).Ignore()));
        var byName = Serialize(new Account(), o => o.ConfigureTypes = cfg => cfg
            .IgnoreType<string>(IgnoreCondition.WhenWritingNull)
            .IgnorePropertyName("Password"));

        Assert.Equal("{\"visits\":0}", byRule);
        Assert.Equal("{\"visits\":0}", byName);
    }

    [Fact]
    public void IgnoreType_KeepsTheNameOrderAndHooksOfTheProperty()
    {
        var json = Serialize(new Account { Nickname = "nick" }, o =>
        {
            o.ConfigureTypes = cfg => cfg
                .IgnoreType<string>(IgnoreCondition.WhenWritingNull)
                .Type<Account>(t => t.Property(x => x.Nickname).Name("alias").Order(5));
            o.Hooks.ShouldSerializeProperty = (_, _, name, _) => name != nameof(Account.Password);
        });

        Assert.Equal("{\"visits\":0,\"alias\":\"nick\"}", json);
    }

    [Fact]
    public void IgnoreType_StillOverridesTheOtherConditionsOfTheProperty()
    {
        var hidden = Serialize(new Account(), o => o.ConfigureTypes = cfg => cfg
            .IgnoreType<string>()
            .Type<Account>(t => t.Property(x => x.Password).Ignore(IgnoreCondition.Never)));
        var shown = Serialize(new Account(), o => o.ConfigureTypes = cfg => cfg
            .IgnoreType<int>(IgnoreCondition.WhenWritingNull)
            .Type<Account>(t => t.Property(x => x.Visits).Ignore(IgnoreCondition.WhenWritingDefault)));

        Assert.Equal("{\"visits\":0}", hidden);
        Assert.Contains("\"visits\":0", shown, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(IgnoreCondition.Never, "{\"nickname\":null,\"password\":\"the-password\",\"visits\":0}")]
    [InlineData(IgnoreCondition.WhenWritingNull, "{\"password\":\"the-password\",\"visits\":0}")]
    [InlineData(IgnoreCondition.WhenWritingDefault, "{\"password\":\"the-password\"}")]
    [InlineData(IgnoreCondition.Always, "{\"password\":\"the-password\"}")]
    public void GlobalIgnoreCondition_IsAppliedWithAndWithoutTheHook(IgnoreCondition condition, string expected)
    {
        Assert.Equal(expected, Serialize(new Account(), o => o.IgnoreCondition = condition));
        Assert.Equal(expected, Serialize(new Account(), o =>
        {
            o.IgnoreCondition = condition;
            o.Hooks.ShouldSerializeProperty = (_, _, _, _) => true;
        }));
    }

    [Theory]
    [InlineData(IgnoreCondition.Never)]
    [InlineData(IgnoreCondition.WhenWritingNull)]
    public void JsonIgnoreAttribute_IsAppliedWithTheHook(IgnoreCondition condition)
        => Assert.Equal("{\"shown\":null}", Serialize(new WithAttributes(), o =>
        {
            o.IgnoreCondition = condition;
            o.Hooks.ShouldSerializeProperty = (_, _, _, _) => true;
        }));

    [Fact]
    public void IgnoreTypeOfANullableProperty_KeepsTheGlobalIgnoreCondition()
        => Assert.Equal("{}", Serialize(new Event(), o =>
        {
            o.IgnoreCondition = IgnoreCondition.WhenWritingNull;
            o.ConfigureTypes = cfg => cfg.IgnoreType<DateTimeOffset>(IgnoreCondition.Never);
        }));

    [Fact]
    public void EveryAdapterSetting_ReachesMvc()
    {
        var settings = typeof(JsonSerializerOptions)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod?.IsPublic == true && p.GetCustomAttribute<ObsoleteAttribute>() is null)
            .Where(p => p.PropertyType == typeof(bool) || p.PropertyType == typeof(int)
                || p.PropertyType == typeof(char) || p.Name is "NewLine" or nameof(JsonSerializerOptions.UnmappedMemberHandling))
            .ToList();
        var defaults = new JsonSerializerOptions();
        var expected = settings.ToDictionary(p => p.Name, p => p.GetValue(defaults) switch
        {
            bool value => !value,
            int value => value + 1,
            JsonUnmappedMemberHandling => JsonUnmappedMemberHandling.Disallow,
            char => '\t',
            string value => value == "\n" ? "\r\n" : "\n",
            var value => (object?)value,
        });

        var actual = GetMvcOptions(options => settings.ForEach(p => p.SetValue(options, expected[p.Name])));

        Assert.Equal(expected, settings.ToDictionary(p => p.Name, p => p.GetValue(actual)));
    }

#if NET9_0_OR_GREATER
    [Fact]
    public void SettingsOfTheApplication_AreKeptWhenTheAdapterDoesNotChangeThem()
    {
        var actual = GetMvcOptions(_ => { }, options => options.RespectNullableAnnotations = true);

        Assert.True(actual.RespectNullableAnnotations);
    }
#endif

    [Fact]
    public void Rules_ApplyToFieldsAndIncludedMembers()
    {
        var options = new JsonSerializationOptions
        {
            ConfigureTypes = cfg => cfg.Type<WithMembers>(t =>
            {
                t.Property(x => x.PublicField).Ignore();
                t.Property(x => x.InternalProperty).Ignore();
            }),
        };
        var json = new SystemTextJsonAdapter(options, o => o.IncludeFields = true).Serialize(new WithMembers());

        Assert.Equal("{}", json);
    }

    [Theory]
    [InlineData(CasingStyle.CamelCase)]
    [InlineData(CasingStyle.SnakeCase)]
    [InlineData(CasingStyle.KebabCase)]
    [InlineData(CasingStyle.PascalCase)]
    public void Metadata_CanBeReadBack(CasingStyle style)
    {
        var adapter = new SystemTextJsonAdapter(new JsonSerializationOptions { CaseStyle = style });
        var metadata = new Metadata
        {
            [Metadata.RequestTypeKey] = "GET",
            [Metadata.TimestampKey] = "now",
            [Metadata.TraceIdKey] = "id",
            [Metadata.PathKey] = "/path",
            [Metadata.ExceptionKey] = null,
            ["custom"] = 1,
        };

        var result = adapter.Deserialize<Metadata>(adapter.Serialize(metadata))!;

        Assert.Equal("GET", result[Metadata.RequestTypeKey]?.ToString());
        Assert.Equal("id", result[Metadata.TraceIdKey]?.ToString());
        Assert.Equal(metadata.Count, result.Count);
    }

    [Fact]
    public void DictionaryKeys_CanBeWrittenUnchanged()
    {
        var options = GetMvcOptions(options => options.DictionaryKeyPolicy = null);
        var value = new Dictionary<string, int> { ["a_b"] = 1, ["aB"] = 2, ["A-b"] = 3 };

        Assert.Equal("{\"a_b\":1,\"aB\":2,\"A-b\":3}", JsonSerializer.Serialize(value, options));
    }
}
