using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.Routing.Models;
using AspNetConventions.Routing.Parsers;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Routing.Conventions
{
    /// <summary>
    /// Applies naming conventions to Razor Page routes.
    /// </summary>
    /// <param name="options">The convention options to apply.</param>
    /// <param name="partManager">The application part manager, used to find the members bound by each page.</param>
    internal sealed class RazorPageRouteConvention(
        IOptions<AspNetConventionOptions> options,
        ApplicationPartManager? partManager = null) : ConventionOptions(options), IPageRouteModelConvention
    {
        private readonly RazorPageBindingResolver _bindingResolver = new(partManager);
        private readonly ConcurrentDictionary<string, HashSet<string>> _unchangedParameters = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Determines whether a page has a route parameter that kept its original name, in which case the property or
        /// handler parameter bound from it must keep its name too.
        /// </summary>
        /// <param name="relativePath">The application-relative path of the page file.</param>
        /// <param name="name">The original parameter name.</param>
        public bool IsUnchangedParameter(string relativePath, string name)
        {
            return _unchangedParameters.TryGetValue(relativePath, out var names) && names.Contains(name);
        }

        public void Apply(PageRouteModel pageModel)
        {
            // Setup options
            CreateOptionSnapshot();

            // Check if route transformation is enabled
            if (!Options.Route.IsEnabled
                || !Options.Route.RazorPages.IsEnabled
                || Options.Route.RazorPages.IsExcluded(pageModel.ViewEnginePath))
            {
                return;
            }

            // A page can have several routes, but each bound member has a single name
            var unchanged = GetUnchangedParameters(pageModel);
            _unchangedParameters[pageModel.RelativePath] = unchanged;

            var caseConverter = Options.Route.GetCaseConverter();
            foreach (var selector in pageModel.Selectors)
            {
                var template = selector.AttributeRouteModel?.Template;
                if (!CanTransform(template))
                {
                    continue;
                }

                var modelContext = RouteModelContext.FromRazorPage(selector, pageModel);

                Options.Route.Hooks.BeforeRouteTransform?.Invoke(template!, modelContext);

                var newTemplate = RouteTransformer.RenameRouteParameters(
                    RouteTransformer.TransformRouteTemplate(template!, caseConverter),
                    name => unchanged.Contains(name) ? name : caseConverter.Convert(name));

                selector.AttributeRouteModel!.Template = newTemplate;
                Options.Route.Hooks.AfterRouteTransform?.Invoke(newTemplate, template!, modelContext);
            }
        }

        private bool CanTransform(string? template)
        {
            return !string.IsNullOrWhiteSpace(template)
                && template.Length <= Options.Route.MaxRouteTemplateLength;
        }

        /// <summary>
        /// Gets the names of the route parameters that keep their original name.
        /// </summary>
        private HashSet<string> GetUnchangedParameters(PageRouteModel pageModel)
        {
            var razorPages = Options.Route.RazorPages;
            var unchanged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var keptByBinding = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (razorPages.PreserveExplicitBindingNames || !razorPages.TransformPropertyNames)
            {
                foreach (var binding in _bindingResolver.GetBindings(pageModel.RelativePath))
                {
                    if ((binding.IsExplicit && razorPages.PreserveExplicitBindingNames)
                        || (binding.IsProperty && !razorPages.TransformPropertyNames))
                    {
                        keptByBinding.Add(binding.Name);
                    }
                }
            }

            var shouldTransform = Options.Route.Hooks.ShouldTransformParameter;
            foreach (var selector in pageModel.Selectors)
            {
                var template = selector.AttributeRouteModel?.Template;
                if (string.IsNullOrWhiteSpace(template))
                {
                    continue;
                }

                var modelContext = RouteModelContext.FromRazorPage(selector, pageModel);
                foreach (var name in RouteParameterPatterns.GetParameterNames(template))
                {
                    if (!razorPages.TransformParameterNames
                        || !CanTransform(template)
                        || keptByBinding.Contains(name)
                        || shouldTransform?.Invoke(new RouteParameterContext(modelContext, name)) == false)
                    {
                        unchanged.Add(name);
                    }
                }
            }

            return unchanged;
        }
    }
}
