using System;
using System.Collections.Generic;
using System.Text;
using AspNetConventions.Http.Services;
using Microsoft.AspNetCore.Mvc;

namespace AspNetConventions.Http.Models
{
    /// <summary>
    /// Contains the validation errors of a request: the path of each invalid member and its messages.
    /// </summary>
    /// <remarks>
    /// The keys are member paths, such as <c>Address.ZipCode</c> or <c>Items[0].UnitPrice</c>. They are part of the
    /// response, so they are always written with its naming convention, even when
    /// <c>JsonSerializationOptions.PreserveDictionaryKeys</c> is enabled. The keys stored here are the original ones:
    /// each serializer converts them when it writes the response.
    /// </remarks>
    public sealed class ValidationErrors : Dictionary<string, string[]>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ValidationErrors"/> class without errors.
        /// </summary>
        public ValidationErrors()
            : base(StringComparer.Ordinal)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ValidationErrors"/> class with a copy of <paramref name="errors"/>.
        /// </summary>
        /// <param name="errors">The messages of each member path.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="errors"/> is null.</exception>
        public ValidationErrors(IEnumerable<KeyValuePair<string, string[]>> errors)
            : base(errors, StringComparer.Ordinal)
        {
        }

        /// <summary>
        /// Gets or sets the values that the endpoint binds, used to find the explicit JSON names of their properties.
        /// </summary>
        internal IReadOnlyList<BoundValue> BoundValues { get; set; } = [];

        /// <summary>
        /// Creates the errors from the value of <c>BadRequest(ModelState)</c>.
        /// </summary>
        /// <param name="modelState">The value to convert.</param>
        /// <returns>The errors, or null if it holds something other than messages.</returns>
        internal static ValidationErrors? FromSerializableError(SerializableError modelState)
        {
            var errors = new ValidationErrors();
            foreach (var (key, value) in modelState)
            {
                if (value is not string[] messages)
                {
                    return null;
                }

                errors[key] = messages;
            }

            return errors;
        }

        /// <summary>
        /// Creates the errors to write in the response, with each key converted to its JSON name.
        /// </summary>
        /// <param name="convertName">Converts a name to the naming convention of the response.</param>
        /// <param name="getProperties">
        /// Returns the CLR name, the JSON name and the type of each property that the serializer writes for a type. It
        /// returns an empty sequence for the types that are not written as objects.
        /// </param>
        /// <returns>The converted errors. The messages of keys that end up with the same name are merged.</returns>
        /// <exception cref="ArgumentNullException">Thrown when a parameter is null.</exception>
        /// <remarks>
        /// Use it in a custom serializer adapter to write the same keys as the built-in one. Each segment of the path
        /// is converted separately, except the text in brackets and the properties with an explicit JSON name.
        /// </remarks>
        public IReadOnlyDictionary<string, IReadOnlyList<string>> ConvertKeys(
            Func<string, string> convertName,
            Func<Type, IEnumerable<(string Name, string JsonName, Type Type)>> getProperties)
        {
            ArgumentNullException.ThrowIfNull(convertName);
            ArgumentNullException.ThrowIfNull(getProperties);

            var result = new Dictionary<string, IReadOnlyList<string>>(Count, StringComparer.Ordinal);

            foreach (var (path, messages) in this)
            {
                var key = ConvertPath(path, convertName, getProperties);
                result[key] = result.TryGetValue(key, out var existing)
                    ? [.. existing, .. messages ?? []]
                    : messages ?? [];
            }

            return result;
        }

        private string ConvertPath(
            string path,
            Func<string, string> convertName,
            Func<Type, IEnumerable<(string Name, string JsonName, Type Type)>> getProperties)
        {
            var result = new StringBuilder(path.Length + 8);

            // The types that can declare the next segment. Empty when they are unknown.
            var types = new List<Type>(BoundValues.Count);
            foreach (var value in BoundValues)
            {
                types.Add(value.Type);
            }

            var isRoot = true;
            var position = 0;

            while (position < path.Length)
            {
                var start = position;
                while (position < path.Length && path[position] is not ('.' or '['))
                {
                    position++;
                }

                var name = path[start..position];

                // "$" is the root of the paths reported by System.Text.Json
                if (isRoot && name == "$")
                {
                    result.Append(name);
                }
                else if (name.Length > 0)
                {
                    (var jsonName, types) = ConvertSegment(name, types, isRoot, convertName, getProperties);
                    result.Append(jsonName);
                    isRoot = false;
                }

                // Indexes and dictionary keys are data
                while (position < path.Length && path[position] == '[')
                {
                    var end = FindClosingBracket(path, position);
                    result.Append(path, position, end - position);
                    position = end;
                    types = GetElementTypes(types);
                    isRoot = false;
                }

                if (position < path.Length && path[position] == '.')
                {
                    result.Append('.');
                    position++;
                }
            }

            return result.ToString();
        }

        private (string JsonName, List<Type> Types) ConvertSegment(
            string name,
            List<Type> types,
            bool isRoot,
            Func<string, string> convertName,
            Func<Type, IEnumerable<(string Name, string JsonName, Type Type)>> getProperties)
        {
            var converted = convertName(name);
            if (string.IsNullOrEmpty(converted))
            {
                converted = name;
            }

            // The name of a parameter or of a bound property, such as "id" or "Input"
            if (isRoot)
            {
                foreach (var value in BoundValues)
                {
                    if (value.Name == name || value.BinderName == name)
                    {
                        return (converted, [value.Type]);
                    }
                }
            }

            // The JSON readers write dictionary keys as a segment: "$.prices.US"
            var dictionary = types.Find(BoundValue.IsDictionary);
            if (dictionary is not null)
            {
                return (name, GetElementTypes([dictionary]));
            }

            // Depending on where the error comes from, the segment is the CLR name, the JSON name or the name that
            // the routing conventions gave to the property ("zip-code")
            var properties = new List<(string Name, string JsonName, Type Type)>();
            foreach (var type in types)
            {
                properties.AddRange(getProperties(type));
            }

            var index = properties.FindIndex(property => property.Name == name);
            if (index < 0)
            {
                index = properties.FindIndex(property => property.JsonName == name);
            }

            if (index < 0)
            {
                index = properties.FindIndex(property => convertName(property.Name) == converted);
            }

            if (index >= 0)
            {
                return (properties[index].JsonName, [properties[index].Type]);
            }

            return (converted, []);
        }

        private static List<Type> GetElementTypes(List<Type> types)
        {
            var result = new List<Type>();
            foreach (var type in types)
            {
                result.AddRange(BoundValue.GetElementTypes(type));
            }

            return result;
        }

        private static int FindClosingBracket(string path, int start)
        {
            // System.Text.Json quotes the keys with special characters: "$['a.b']"
            var isQuoted = start + 1 < path.Length && path[start + 1] == '\'';
            var end = path.IndexOf(isQuoted ? "']" : "]", start, StringComparison.Ordinal);

            return end < 0 ? path.Length : end + (isQuoted ? 2 : 1);
        }
    }
}
