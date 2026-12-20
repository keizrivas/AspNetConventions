using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Routing.Conventions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace AspNetConventions.UI.TagHelpers
{
    /// <summary>
    /// Base Tag Helper that provides common functionality for all convention-based Tag Helpers.
    /// </summary>
    /// <param name="options">The convention options, injected via dependency injection.</param>
    public abstract class ConventionTagHelper(IOptions<AspNetConventionOptions> options) : TagHelper
    {
        /// <summary>
        /// Delegate that can be assigned to perform additional processing during the Tag Helper's Process method.
        /// </summary>
        /// <param name="context">The tag helper context.</param>
        /// <param name="output">The tag helper output.</param>
        /// <param name="propertyName">The original property name.</param>
        /// <param name="transformedName">The transformed property name.</param>
        public delegate void OnProcessCallback(
            TagHelperContext context,
            TagHelperOutput output,
            string propertyName,
            string transformedName);

        // Cache to store transformed property names for performance optimization
        private static readonly ConcurrentDictionary<PropertyNameKey, string> _propertyCache = new();

        // Store the convention options
        internal readonly IOptions<AspNetConventionOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

        // Define the constant for the "asp-for" attribute name
        internal const string ForAttributeName = "asp-for";

        // Set a high order value to ensure that this Tag Helper runs after most 
        // other Tag Helpers, allowing it to modify the output as needed.
        public override int Order => 10000;

        /// <summary>
        /// The ModelExpression representing the model property that this Tag Helper is associated with. 
        /// </summary>
        [HtmlAttributeName(ForAttributeName)]
        public virtual required ModelExpression ForModel { get; set; } = default!;

        /// <summary>
        /// The ViewContext, which provides access to the current view's context, including the model metadata.
        /// </summary>
        [ViewContext]
        [HtmlAttributeNotBound]
        public ViewContext ViewContext { get; set; } = default!;

        /// <summary>
        /// An optional callback that can be assigned by derived Tag Helpers.
        /// </summary>
        public OnProcessCallback? OnProcess { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            base.Process(context, output);

            // Names that model binding doesn't transform must be rendered as they are
            if (output == null || !IsTransformed())
            {
                return;
            }

            var preserveExplicitNames = ShouldPreserveExplicitNames();

            // The same expression can have a different explicit name in each model
            var cacheKey = new PropertyNameKey(
                _options.Value,
                ViewContext?.ViewData?.ModelMetadata?.ModelType,
                ForModel.Metadata.ContainerType,
                ForModel.Name,
                preserveExplicitNames);

            // Check if the transformed property name is already cached
            if (!_propertyCache.TryGetValue(cacheKey, out var propertyName))
            {
                var caseConverter = _options.Value.Route.GetCaseConverter();
                propertyName = preserveExplicitNames
                    ? GetPropertyName(caseConverter)
                    : caseConverter.Convert(GetPropertyName());

                // Cache the transformed property name
                _propertyCache[cacheKey] = propertyName;
            }

            // If an OnProcess callback is defined, invoke it to allow for custom 
            // processing of the tag output. This allows derived Tag Helpers to modify the output.
            if (OnProcess != null)
            {
                OnProcess.Invoke(context, output, ForModel.Name, propertyName);
                return;
            }

            // Set "name" attribute (default for input, textarea, select) to the 
            // transformed property name to ensure correct model binding.
            var originalName = output.Attributes.TryGetAttribute("name", out var nameAttribute)
                ? nameAttribute.Value?.ToString()
                : null;

            output.Attributes.RemoveAll("name");
            output.Attributes.Add("name", propertyName);

            RenameCheckboxHiddenInput(output, originalName, propertyName);
        }

        /// <summary>
        /// Renames the hidden <c>false</c> field that ASP.NET Core renders for a checkbox, so it posts
        /// under the same transformed name as the checkbox itself.
        /// </summary>
        /// <param name="output">The tag helper output of the checkbox.</param>
        /// <param name="originalName">The name ASP.NET Core generated for the checkbox.</param>
        /// <param name="transformedName">The transformed name.</param>
        private void RenameCheckboxHiddenInput(TagHelperOutput output, string? originalName, string transformedName)
        {
            if (string.IsNullOrEmpty(originalName)
                || string.Equals(originalName, transformedName, StringComparison.Ordinal)
                || !output.Attributes.TryGetAttribute("type", out var typeAttribute)
                || !string.Equals(typeAttribute.Value?.ToString(), "checkbox", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // Default mode: the hidden field is rendered at the end of the form
            var formContext = ViewContext?.FormContext;
            if (formContext?.HasEndOfFormContent == true)
            {
                foreach (var content in formContext.EndOfFormContent)
                {
                    if (content is TagBuilder tagBuilder
                        && tagBuilder.Attributes.TryGetValue("type", out var type)
                        && string.Equals(type, "hidden", StringComparison.OrdinalIgnoreCase)
                        && tagBuilder.Attributes.TryGetValue("name", out var name)
                        && string.Equals(name, originalName, StringComparison.Ordinal))
                    {
                        tagBuilder.Attributes["name"] = transformedName;
                    }
                }
            }

            // Inline mode: the hidden field is rendered right after the checkbox
            if (!output.PostElement.IsEmptyOrWhiteSpace)
            {
                var html = output.PostElement.GetContent();
                var original = $"name=\"{HtmlEncoder.Default.Encode(originalName)}\"";

                if (html.Contains(original, StringComparison.Ordinal))
                {
                    var replacement = $"name=\"{HtmlEncoder.Default.Encode(transformedName)}\"";
                    output.PostElement.SetHtmlContent(html.Replace(original, replacement, StringComparison.Ordinal));
                }
            }
        }

        /// <summary>
        /// This method ensures that the correct property name is used for transformation, especially in 
        /// cases where the model has nested properties or custom binder names.
        /// </summary>
        /// <param name="implicitNameConverter">
        /// When set, converts only the parts without a binder model name, so the result needs no further transformation.
        /// </param>
        /// <returns>The property name.</returns>
        private string GetPropertyName(ICaseConverter? implicitNameConverter = null)
        {
            string ResolveName(string? binderModelName, string name)
                => binderModelName ?? implicitNameConverter?.Convert(name) ?? name;

            // Split the model expression name to handle nested properties
            var parts = ForModel.Name.Split('.');

            // Get the property name from the metadata, considering any custom binder model names
            var metadata = ForModel.Metadata;
            if (string.IsNullOrEmpty(metadata.BinderModelName ?? metadata.PropertyName))
            {
                return ResolveName(null, ForModel.Name);
            }

            var propertyName = ResolveName(metadata.BinderModelName, metadata.PropertyName ?? ForModel.Name);
            if (parts.Length == 1)
            {
                return propertyName;
            }

            // Get container metadata
            var containerName = parts[0];
            var modelMetadata = ViewContext.ViewData.ModelMetadata;
            var containerMetadata = FindProperty(modelMetadata, containerName);

            // Get the container prefix
            var prefix = ResolveName(containerMetadata?.BinderModelName, containerName);

            // Handle nested properties
            if (parts.Length > 2)
            {
                var currentMetadata = containerMetadata;
                // A list, not a set: the same name can appear at several levels (Home.Address.Home.Street)
                var nestedParts = new List<string>(parts.Length) { prefix };

                // Iterate through the nested properties and build the 
                // transformed name, considering any custom binder model names
                for (int i = 1; i < parts.Length - 1; i++)
                {
                    var nestedProperty = FindProperty(currentMetadata, parts[i]);

                    var nestedName = ResolveName(nestedProperty?.BinderModelName, parts[i]);

                    nestedParts.Add(nestedName);
                    currentMetadata = nestedProperty;
                }

                nestedParts.Add(propertyName);
                return string.Join('.', nestedParts);
            }

            return $"{prefix}.{propertyName}";
        }

        /// <summary>
        /// Determines whether the conventions apply to the page or controller rendering the view.
        /// </summary>
        private bool IsTransformed()
        {
            var route = _options.Value.Route;
            if (!route.IsEnabled)
            {
                return false;
            }

            switch (ViewContext?.ActionDescriptor)
            {
                case PageActionDescriptor page:
                    return route.RazorPages.IsEnabled
                        && route.RazorPages.TransformPropertyNames
                        && !route.RazorPages.IsExcluded(page.ViewEnginePath);

                case ControllerActionDescriptor action:
                    action.RouteValues.TryGetValue("area", out var area);
                    return route.Controllers.IsEnabled
                        && !route.Controllers.IsExcluded(action.ControllerName, area);

                default:
                    return true;
            }
        }

        /// <summary>
        /// Determines whether explicit names are preserved for the page or controller rendering the view.
        /// </summary>
        private bool ShouldPreserveExplicitNames()
        {
            var route = _options.Value.Route;

            return ViewContext?.ActionDescriptor is PageActionDescriptor
                ? route.RazorPages.PreserveExplicitBindingNames
                : route.Controllers.PreserveExplicitBindingNames;
        }

        /// <summary>
        /// Identifies a transformed property name in the cache.
        /// </summary>
        /// <param name="Options">The options of the application, since a process can host several.</param>
        /// <param name="ViewModelType">The model type of the view, which declares the prefix of nested names.</param>
        /// <param name="ContainerType">The type that declares the property.</param>
        /// <param name="Expression">The model expression, such as <c>Form.UserName</c>.</param>
        /// <param name="PreserveExplicitNames">Whether explicit names are preserved.</param>
        private readonly record struct PropertyNameKey(
            AspNetConventionOptions Options,
            Type? ViewModelType,
            Type? ContainerType,
            string Expression,
            bool PreserveExplicitNames);

        private static ModelMetadata? FindProperty(ModelMetadata? metadata, string propertyName)
        {
            if (metadata is null)
            {
                return null;
            }

            var properties = metadata.Properties;
            for (var i = 0; i < properties.Count; i++)
            {
                if (properties[i].PropertyName == propertyName)
                {
                    return properties[i];
                }
            }

            return null;
        }
    }
}
