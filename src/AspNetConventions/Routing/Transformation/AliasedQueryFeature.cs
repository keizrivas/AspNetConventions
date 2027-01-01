using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;

namespace AspNetConventions.Routing.Transformation
{
    /// <summary>
    /// Exposes the query string values sent with the transformed names under the names a Minimal API handler binds.
    /// </summary>
    /// <param name="inner">The query feature of the request.</param>
    /// <param name="aliases">The transformed names, keyed by the name the handler binds.</param>
    /// <remarks>
    /// Only lookups by name are redirected. Enumerating the query returns the keys sent by the client, and the
    /// query string of the request is not modified.
    /// </remarks>
    internal sealed class AliasedQueryFeature(
        IQueryFeature inner,
        IReadOnlyDictionary<string, string> aliases) : IQueryFeature
    {
        private AliasedQueryCollection? _query;

        /// <inheritdoc/>
        public IQueryCollection Query
        {
            get
            {
                var current = inner.Query;
                if (_query == null || !ReferenceEquals(_query.Inner, current))
                {
                    _query = new AliasedQueryCollection(current, aliases);
                }

                return _query;
            }
            set => inner.Query = value;
        }

        private sealed class AliasedQueryCollection(
            IQueryCollection inner,
            IReadOnlyDictionary<string, string> aliases) : IQueryCollection
        {
            public IQueryCollection Inner => inner;

            public int Count => inner.Count;

            public ICollection<string> Keys => inner.Keys;

            public StringValues this[string key] => inner[Resolve(key)];

            public bool ContainsKey(string key) => inner.ContainsKey(Resolve(key));

            public bool TryGetValue(string key, [MaybeNullWhen(false)] out StringValues value)
                => inner.TryGetValue(Resolve(key), out value);

            public IEnumerator<KeyValuePair<string, StringValues>> GetEnumerator() => inner.GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            private string Resolve(string key) => aliases.TryGetValue(key, out var transformed) ? transformed : key;
        }
    }
}
