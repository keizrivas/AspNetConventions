using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.Core.Enums.Json;
using AspNetConventions.Http.Models;
using AspNetConventions.Responses.Models;

namespace AspNetConventions.Serialization.Configuration
{
    /// <summary>
    /// The JSON rules of the response types of AspNetConventions.
    /// </summary>
    internal static class DefaultJsonTypeRules
    {
        /// <summary>
        /// Adds the property order and ignore rules of the response types to <paramref name="builder"/>.
        /// </summary>
        /// <param name="builder">The builder to add the rules to.</param>
        internal static void Apply(JsonTypesConfigurationBuilder builder)
        {
            builder
                .Type<ApiResponse>(t =>
                {
                    t.Property(x => x.Status).Order(1);
                    t.Property(x => x.StatusCode).Order(2);
                    t.Property(x => x.Message).Order(4);
                    t.Property(x => x.Metadata)
                        .Order(6)
                        .Ignore(IgnoreCondition.WhenWritingNull);
                })
                .Type<DefaultApiResponse>(t =>
                {
                    t.Property(x => x.Data).Order(5);
                    t.Property(x => x.Pagination)
                        .Order(7)
                        .Ignore(IgnoreCondition.WhenWritingNull);
                })
                .Type<DefaultApiErrorResponse>(t =>
                {
                    t.Property(x => x.Type).Order(3);
                    t.Property(x => x.Errors).Order(5);
                })
                .Type<PaginationMetadata>(t =>
                {
                    t.Property(x => x.Links).Ignore(IgnoreCondition.WhenWritingNull);
                    t.Property(x => x.HasNextPage).Ignore(IgnoreCondition.WhenWritingNull);
                    t.Property(x => x.HasPreviousPage).Ignore(IgnoreCondition.WhenWritingNull);
                });
        }
    }
}
