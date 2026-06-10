using System;
using System.Collections.Generic;
using System.Reflection;
using AspNetConventions.ExceptionHandling.Abstractions;

namespace AspNetConventions.ExceptionHandling.Mappers
{
    internal sealed class ExceptionMapperBuilder
    {
        /// <summary>
        /// Scans the specified assemblies for all concrete, non-generic implementations of
        /// <see cref="IExceptionMapper"/> that expose a public parameterless constructor,
        /// instantiates each one, and registers it in the provided mappers collection.
        /// </summary>
        /// <param name="mappers">The collection of manually registered mappers.</param>
        /// <param name="assemblies">One or more assemblies to scan.</param>
        public static HashSet<IExceptionMapper> ScanAssemblies(HashSet<IExceptionMapper> mappers, params Assembly[] assemblies)
        {
            ArgumentNullException.ThrowIfNull(assemblies);
            ArgumentNullException.ThrowIfNull(mappers);

            var registeredTypes = new HashSet<Type>();
            foreach (var mapper in mappers)
            {
                registeredTypes.Add(mapper.GetType());
            }

            foreach (var assembly in assemblies)
            {
                ArgumentNullException.ThrowIfNull(assembly);

                foreach (var type in assembly.GetTypes())
                {
                    if (type.IsAbstract || type.IsGenericTypeDefinition || !type.IsClass)
                    {
                        continue;
                    }

                    if (!typeof(IExceptionMapper).IsAssignableFrom(type))
                    {
                        continue;
                    }

                    if (type.GetConstructor(Type.EmptyTypes) is null)
                    {
                        continue;
                    }

                    if (!registeredTypes.Add(type))
                    {
                        continue;
                    }

                    mappers.Add((IExceptionMapper)Activator.CreateInstance(type)!);
                }
            }

            return mappers;
        }
    }
}
