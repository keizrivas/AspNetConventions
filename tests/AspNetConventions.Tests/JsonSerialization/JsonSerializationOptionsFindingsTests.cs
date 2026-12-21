using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums.Json;
using AspNetConventions.Serialization.Adapters;
using Xunit;

namespace AspNetConventions.Tests.JsonSerialization;

public class JsonSerializationOptionsFindingsTests
{
    private sealed record NumberRecord(double Value);

    private sealed record ConvertedRecord(DateOnly Day);

    private sealed class FixedDateOnlyConverter : JsonConverter<DateOnly>
    {
        public override DateOnly Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, DateOnly value, JsonSerializerOptions options)
            => writer.WriteStringValue("converted");
    }

    [Fact]
    public void NumberHandling_FlagsCanBeCombined()
    {
        var options = new JsonSerializationOptions
        {
            NumberHandling = NumberHandling.AllowReadingFromString | NumberHandling.AllowNamedFloatingPointLiterals,
        };

        var serializerOptions = new SystemTextJsonAdapter(options).GetOptions();

        Assert.Equal(
            JsonNumberHandling.AllowReadingFromString | JsonNumberHandling.AllowNamedFloatingPointLiterals,
            serializerOptions.NumberHandling);

        // Both behaviours apply at once
        Assert.Equal("{\"value\":\"NaN\"}", JsonSerializer.Serialize(new NumberRecord(double.NaN), serializerOptions));
        Assert.Equal(1.5, JsonSerializer.Deserialize<NumberRecord>("{\"value\":\"1.5\"}", serializerOptions)!.Value);
    }

    [Fact]
    public void Converters_CanBeAdded_AndAreUsedBySerializer()
    {
        var options = new JsonSerializationOptions();
        options.Converters.Add(new FixedDateOnlyConverter());

        var json = new SystemTextJsonAdapter(options).Serialize(new ConvertedRecord(new DateOnly(2026, 1, 1)));

        Assert.Equal("{\"day\":\"converted\"}", json);
    }

    [Fact]
    public void Clone_CopiesConverters_Independently()
    {
        var options = new JsonSerializationOptions();
        options.Converters.Add(new FixedDateOnlyConverter());

        var clone = (JsonSerializationOptions)options.Clone();
        clone.Converters.Clear();

        Assert.Single(options.Converters);
    }

    [Fact]
    public void ConfigureAdapter_CallbackIsApplied()
    {
        var options = new JsonSerializationOptions();
        options.ConfigureAdapter<SystemTextJsonAdapter, JsonSerializerOptions>(serializerOptions =>
        {
            serializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
            serializerOptions.Converters.Add(new FixedDateOnlyConverter());
        });

        var serializerOptions = (JsonSerializerOptions)options.GetSerializerOptions();

        Assert.Same(JavaScriptEncoder.UnsafeRelaxedJsonEscaping, serializerOptions.Encoder);
        Assert.Contains(serializerOptions.Converters, converter => converter is FixedDateOnlyConverter);
    }
}
