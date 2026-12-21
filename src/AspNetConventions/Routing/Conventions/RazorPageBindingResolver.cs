using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor.Compilation;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.RazorPages.Infrastructure;

namespace AspNetConventions.Routing.Conventions
{
    /// <summary>
    /// Finds the properties and handler parameters of a Razor Page that can be bound from route values.
    /// </summary>
    /// <param name="partManager">The application part manager that provides the compiled pages.</param>
    /// <remarks>
    /// Page route conventions run before the page model is loaded, so the names are read from the compiled page type.
    /// </remarks>
    internal sealed class RazorPageBindingResolver(ApplicationPartManager? partManager)
    {
        private Dictionary<string, Type>? _pageTypes;

        /// <summary>
        /// Gets the members of a page that can be bound from route values.
        /// </summary>
        /// <param name="relativePath">The application-relative path of the page file.</param>
        /// <returns>The members, or an empty list when the page was not compiled at build time.</returns>
        public List<PageBinding> GetBindings(string relativePath)
        {
            var bindings = new List<PageBinding>();

            _pageTypes ??= GetPageTypes();
            if (!_pageTypes.TryGetValue(relativePath, out var pageType))
            {
                return bindings;
            }

            var handlerType = GetHandlerType(pageType);

            foreach (var property in handlerType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var bindingInfo = BindingInfo.GetBindingInfo(property.GetCustomAttributes(inherit: true));
                if (bindingInfo != null
                    || property.DeclaringType?.IsDefined(typeof(BindPropertiesAttribute), inherit: true) == true)
                {
                    AddBinding(bindings, property.Name, bindingInfo, isProperty: true);
                }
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
                    AddBinding(
                        bindings,
                        parameter.Name!,
                        BindingInfo.GetBindingInfo(parameter.GetCustomAttributes(inherit: true)),
                        isProperty: false);
                }
            }

            return bindings;
        }

        private static void AddBinding(List<PageBinding> bindings, string name, BindingInfo? bindingInfo, bool isProperty)
        {
            // No binding source means any source, including route values
            if (bindingInfo?.BindingSource?.CanAcceptDataFrom(BindingSource.Path) == false)
            {
                return;
            }

            var isExplicit = !string.IsNullOrWhiteSpace(bindingInfo?.BinderModelName);
            bindings.Add(new PageBinding(isExplicit ? bindingInfo!.BinderModelName! : name, isExplicit, isProperty));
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

        /// <summary>
        /// A page member that can be bound from route values.
        /// </summary>
        /// <param name="Name">The original binding name.</param>
        /// <param name="IsExplicit">Whether the name was set in a binding attribute.</param>
        /// <param name="IsProperty">Whether the member is a property instead of a handler parameter.</param>
        internal readonly record struct PageBinding(string Name, bool IsExplicit, bool IsProperty);
    }
}
