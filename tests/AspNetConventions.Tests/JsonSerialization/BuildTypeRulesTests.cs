using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.Core.Enums.Json;
using AspNetConventions.Http.Models;
using Xunit;
using static AspNetConventions.Tests.JsonSerialization.JsonTypesConfigurationBuilderTests;

namespace AspNetConventions.Tests.JsonSerialization;

/// <summary>
/// Tests for <see cref="JsonSerializationOptions.BuildTypeRules"/>, the rules that serializer adapters apply.
/// </summary>
public class BuildTypeRulesTests
{
    [Fact]
    public void IncludesTheRulesOfTheResponseTypes()
    {
        var rules = new JsonSerializationOptions().BuildTypeRules();

        Assert.Equal(1, rules.PropertyRules[typeof(ApiResponse)][nameof(ApiResponse.Status)].Order);
        Assert.Equal(2, rules.PropertyRules[typeof(ApiResponse)][nameof(ApiResponse.StatusCode)].Order);
        Assert.Equal(
            IgnoreCondition.WhenWritingNull,
            rules.PropertyRules[typeof(PaginationMetadata)][nameof(PaginationMetadata.Links)].Ignore);
    }

    [Fact]
    public void ConfigureTypes_OverridesTheRulesOfTheResponseTypes()
    {
        var options = new JsonSerializationOptions
        {
            ConfigureTypes = types => types.Type<ApiResponse>(t => t.Property(x => x.Message).Order(10)),
        };

        var apiResponseRules = options.BuildTypeRules().PropertyRules[typeof(ApiResponse)];

        Assert.Equal(10, apiResponseRules[nameof(ApiResponse.Message)].Order);
        Assert.Equal(1, apiResponseRules[nameof(ApiResponse.Status)].Order);
    }

    [Fact]
    public void IncludesTheRulesOfTheScannedAssemblies()
    {
        var options = new JsonSerializationOptions();
        options.ScanAssemblies(typeof(BuildTypeRulesTests).Assembly);

        var rules = options.BuildTypeRules();

        Assert.Equal(IgnoreCondition.Always, rules.PropertyRules[typeof(ScannedModel)][nameof(ScannedModel.Secret)].Ignore);
    }

    [Fact]
    public void ReturnsANewSnapshotOnEachCall()
    {
        var options = new JsonSerializationOptions();

        Assert.NotSame(options.BuildTypeRules(), options.BuildTypeRules());
    }
}
