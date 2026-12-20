using System;
using System.Collections.Concurrent;
using System.Reflection;

namespace AspNetConventions.Routing.ModelBinding
{
    /// <summary>
    /// Tracks the complex types whose property names are transformed for model binding.
    /// </summary>
    /// <remarks>
    /// Registered as a singleton, so each application has its own set of types. The routing conventions add the types
    /// bound by the controllers and pages they apply to, which leaves disabled and excluded ones untouched.
    /// </remarks>
    internal sealed class ComplexTypeRegistry
    {
        // Stops types that expand forever, such as Node<T> with a Node<List<T>> property
        private const int MaxDepth = 32;

        private readonly ConcurrentDictionary<Type, bool> _types = new();

        /// <summary>
        /// Adds a type and every complex type reachable through its properties, collections included.
        /// </summary>
        /// <param name="type">The type to add.</param>
        /// <param name="isRazorPage">Whether the type is bound by a Razor Page instead of a controller.</param>
        public void Register(Type type, bool isRazorPage) => Register(type, isRazorPage, depth: 0);

        /// <summary>
        /// Determines whether the property names of a type are transformed.
        /// </summary>
        /// <param name="type">The type to look up.</param>
        /// <param name="isRazorPage">Whether the type was first added by a Razor Page.</param>
        /// <returns>True if the type was registered; otherwise, false.</returns>
        public bool TryGet(Type type, out bool isRazorPage) => _types.TryGetValue(type, out isRazorPage);

        private void Register(Type type, bool isRazorPage, int depth)
        {
            if (depth > MaxDepth || type.IsByRef || type.IsPointer)
            {
                return;
            }

            type = Nullable.GetUnderlyingType(type) ?? type;

            if (type.IsArray)
            {
                Register(type.GetElementType()!, isRazorPage, depth + 1);
                return;
            }

            // Collection items and dictionary values
            if (type.IsGenericType)
            {
                foreach (var argument in type.GetGenericArguments())
                {
                    Register(argument, isRazorPage, depth + 1);
                }
            }

            if (type.Assembly == typeof(object).Assembly
                || !ModelTypeClassifier.IsComplexType(type)
                || !_types.TryAdd(type, isRazorPage))
            {
                return;
            }

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                Register(property.PropertyType, isRazorPage, depth + 1);
            }
        }
    }
}
