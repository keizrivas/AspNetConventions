using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor.Compilation;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.RazorPages.Infrastructure;

namespace AspNetConventions.Routing.Conventions
{
    /// <summary>
    /// Finds the explicit binding names declared by a Razor Page that can be bound from route values.
    /// </summary>
    /// <param name="partManager">The application part manager that provides the compiled pages.</param>
    /// <remarks>
    /// Page route conventions run before the page model is loaded, so the names are read from the compiled page type.
    /// </remarks>
    internal sealed class RazorPageExplicitNameResolver(ApplicationPartManager? partManager)
    {
        private Dictionary<string, Type>? _pageTypes;

        /// <summary>
        /// Gets the explicit binding names declared by the properties and handler parameters of a page.
        /// </summary>
        /// <param name="relativePath">The application-relative path of the page file.</param>
        /// <returns>The explicit names, or <see langword="null"/> when there are none.</returns>
        public HashSet<string>? GetExplicitNames(string relativePath)
        {
            _pageTypes ??= GetPageTypes();
            if (!_pageTypes.TryGetValue(relativePath, out var pageType))
            {
                return null;
            }

            HashSet<string>? names = null;
            var handlerType = GetHandlerType(pageType);

            foreach (var property in handlerType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                AddExplicitName(property.GetCustomAttributes(inherit: true), ref names);
            }

            foreach (var method in handlerType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                // Handler methods are named On{Verb}[Handler][Async]
                if (!method.Name.StartsWith("On", StringComparison.Ordinal)
                    || method.IsDefined(typeof(NonHandlerAttribute), inherit: true))
                {
                    continue;
                }

                foreach (var parameter in method.GetParameters())
                {
                    AddExplicitName(parameter.GetCustomAttributes(inherit: true), ref names);
                }
            }

            return names;
        }

        private static void AddExplicitName(object[] attributes, ref HashSet<string>? names)
        {
            var bindingInfo = BindingInfo.GetBindingInfo(attributes);
            if (string.IsNullOrWhiteSpace(bindingInfo?.BinderModelName))
            {
                return;
            }

            // [BindProperty] has no binding source, which means any source including route values
            if (bindingInfo.BindingSource != null
                && !bindingInfo.BindingSource.CanAcceptDataFrom(BindingSource.Path))
            {
                return;
            }

            // Route value names are case-insensitive
            names ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            names.Add(bindingInfo.BinderModelName);
        }

        /// <summary>
        /// Gets the type that declares the handlers: the page model, or the page itself when it has no page model.
        /// </summary>
        private static Type GetHandlerType(Type pageType)
        {
            var modelType = pageType.GetProperty("Model")?.PropertyType;

            return modelType?.IsDefined(typeof(PageModelAttribute), inherit: true) == true
                ? modelType
                : pageType;
        }

        private Dictionary<string, Type> GetPageTypes()
        {
            var pageTypes = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
            if (partManager == null)
            {
                return pageTypes;
            }

            var feature = new ViewsFeature();
            partManager.PopulateFeature(feature);

            foreach (var descriptor in feature.ViewDescriptors)
            {
                if (descriptor.Type != null && typeof(PageBase).IsAssignableFrom(descriptor.Type))
                {
                    // The first descriptor wins, as in ASP.NET Core
                    pageTypes.TryAdd(descriptor.RelativePath, descriptor.Type);
                }
            }

            return pageTypes;
        }
    }
}
