using System;

namespace AspNetConventions.Core.Enums.Json
{
    /// <summary>
    /// Specifies how numbers are handled during JSON serialization and deserialization.
    /// </summary>
    /// <remarks>
    /// Values can be combined, and match <c>System.Text.Json.Serialization.JsonNumberHandling</c>.
    /// </remarks>
    [Flags]
    public enum NumberHandling
    {
        /// <summary>
        /// Numbers are handled strictly according to JSON specification.
        /// </summary>
        Strict = 0,

        /// <summary>
        /// Allows reading numbers from JSON strings during deserialization.
        /// </summary>
        AllowReadingFromString = 1,

        /// <summary>
        /// Writes numbers as strings during serialization.
        /// </summary>
        WriteAsString = 2,

        /// <summary>
        /// Allows reading and writing named floating-point literals (e.g., NaN, Infinity).
        /// </summary>
        AllowNamedFloatingPointLiterals = 4,
    }
}
