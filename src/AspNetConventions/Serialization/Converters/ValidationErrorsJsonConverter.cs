using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using AspNetConventions.Http.Models;

namespace AspNetConventions.Serialization.Converters
{
    /// <summary>
    /// A JSON converter for <see cref="ValidationErrors"/> that applies the configured naming policy to the member
    /// paths, whatever <see cref="JsonSerializerOptions.DictionaryKeyPolicy"/> is.
    /// </summary>
    /// <param name="policy">The naming policy to apply. When <see langword="null"/>, names are written as-is.</param>
    internal sealed class ValidationErrorsJsonConverter(JsonNamingPolicy? policy) : JsonConverter<ValidationErrors>
    {
        /// <inheritdoc />
        public override ValidationErrors? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var errors = JsonSerializer.Deserialize<Dictionary<string, string[]>>(ref reader, options);
            return errors is null ? null : new ValidationErrors(errors);
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, ValidationErrors value, JsonSerializerOptions options)
        {
            var errors = value.ConvertKeys(
                name => policy?.ConvertName(name) ?? name,
                type => GetProperties(type, options));

            writer.WriteStartObject();

            foreach (var (path, messages) in errors)
            {
                writer.WriteStartArray(path);
                foreach (var message in messages)
                {
                    writer.WriteStringValue(message);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        private static List<(string Name, string JsonName, Type Type)> GetProperties(
            Type type,
            JsonSerializerOptions options)
        {
            var properties = new List<(string Name, string JsonName, Type Type)>();

            try
            {
                var info = options.GetTypeInfo(type);
                if (info.Kind == JsonTypeInfoKind.Object)
                {
                    foreach (var property in info.Properties)
                    {
                        var name = (property.AttributeProvider as MemberInfo)?.Name ?? property.Name;
                        properties.Add((name, property.Name, property.PropertyType));
                    }
                }
            }
            catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException or ArgumentException)
            {
                // A model bound from a form or the query string may not be serializable. The errors still have to be
                // written, so its names are only converted.
            }

            return properties;
        }
    }
}
