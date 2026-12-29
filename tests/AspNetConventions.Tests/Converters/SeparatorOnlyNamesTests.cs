using System.Text.Json;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Converters;
using AspNetConventions.Core.Enums;
using AspNetConventions.Serialization.Adapters;
using Xunit;

namespace AspNetConventions.Tests.Converters;

/// <summary>
/// Dictionary keys are converted too and can come from a request, so a name without any word must not fail.
/// </summary>
public class SeparatorOnlyNamesTests
{
    public static TheoryData<CasingStyle, string> Cases
    {
        get
        {
            var cases = new TheoryData<CasingStyle, string>();
            foreach (var style in new[] { CasingStyle.SnakeCase, CasingStyle.KebabCase, CasingStyle.CamelCase, CasingStyle.PascalCase })
            {
                foreach (var name in new[] { "_", "-", "_-_" })
                {
                    cases.Add(style, name);
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Convert_ReturnsAnEmptyName(CasingStyle style, string name)
        => Assert.Equal(string.Empty, CaseConverterFactory.Create(style).Convert(name));

    [Theory]
    [MemberData(nameof(Cases))]
    public void DictionaryKey_IsSerialized(CasingStyle style, string name)
    {
        var adapter = new SystemTextJsonAdapter(new JsonSerializationOptions { CaseStyle = style });

        using var json = JsonDocument.Parse(adapter.Serialize(new Dictionary<string, int> { [name] = 7 }));

        Assert.Equal(7, json.RootElement.EnumerateObject().Single().Value.GetInt32());
    }
}
