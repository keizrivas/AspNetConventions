using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.Routing.ModelBinding;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Routing.Conventions
{
    /// <summary>
    /// Applies naming conventions to the bound properties and handler parameters of Razor Pages.
    /// </summary>
    /// <param name="options">The convention options to apply.</param>
    /// <param name="routeConvention">The convention that named the route parameters of each page.</param>
    /// <param name="complexTypes">The registry that receives the complex types bound by each page.</param>
    internal sealed class RazorPageParameterConvention(
        IOptions<AspNetConventionOptions> options,
        RazorPageRouteConvention routeConvention,
        ComplexTypeRegistry complexTypes) : ConventionOptions(options), IPageApplicationModelConvention
    {
        public void Apply(PageApplicationModel model)
        {
            // Setup options
            CreateOptionSnapshot();

            var razorPages = Options.Route.RazorPages;
            if (!Options.Route.IsEnabled || !razorPages.IsEnabled || razorPages.IsExcluded(model.ViewEnginePath))
            {
                return;
            }

            // Page model properties ([BindProperty], [BindProperties] and [From*])
            if (razorPages.TransformPropertyNames)
            {
                foreach (var property in model.HandlerProperties)
                {
                    ApplyToMember(model, property, transformName: true);
                }
            }

            // Page handler method parameters
            foreach (var handler in model.HandlerMethods)
            {
                foreach (var parameter in handler.Parameters)
                {
                    ApplyToMember(model, parameter, razorPages.TransformParameterNames);
                }
            }
        }

        private void ApplyToMember(PageApplicationModel page, ParameterModelBase member, bool transformName)
        {
            var bindingContext = BindingDescriptor.GetBindingContext(member);
            if (!bindingContext.IsBindable
                || bindingContext.BindingSource == BindingSource.Body
                || bindingContext.BindingSource == BindingSource.Services)
            {
                return;
            }

            complexTypes.Register(bindingContext.ModelType, isRazorPage: true);

            if (!transformName
                || BindingDescriptor.HasFixedName(bindingContext, Options.Route.RazorPages.PreserveExplicitBindingNames)
                || routeConvention.IsUnchangedParameter(page.RelativePath, bindingContext.ModelName))
            {
                return;
            }

            // Handler parameters such as [FromQuery] Filter filter bind without a prefix
            if (bindingContext.MetadataKind == ModelMetadataKind.Parameter
                && !BindingDescriptor.ShouldSetBinderModelName(bindingContext, out _))
            {
                return;
            }

            BindingDescriptor.SetTransformedName(member, bindingContext, Options.Route.GetCaseConverter());
        }
    }
}
