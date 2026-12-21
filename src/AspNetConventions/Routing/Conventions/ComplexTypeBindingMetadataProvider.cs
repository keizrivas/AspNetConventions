using System;
using System.Reflection;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.Extensions;
using AspNetConventions.Routing.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Routing.Conventions
{
    /// <summary>
    /// Transforms the binding names of the properties, and record constructor parameters, of complex types.
    /// </summary>
    /// <param name="options">The options used to configure conventions.</param>
    /// <param name="complexTypes">The complex types found by the routing conventions.</param>
    /// <param name="logger">The logger instance for logging convention processing details.</param>
    internal sealed class ComplexTypeBindingMetadataProvider(
        IOptions<AspNetConventionOptions> options,
        ComplexTypeRegistry complexTypes,
        ILogger<ComplexTypeBindingMetadataProvider> logger) : ConventionOptions(options), IBindingMetadataProvider
    {
        /// <summary>
        /// Creates binding metadata for complex type properties based on the configured conventions.
        /// </summary>
        /// <param name="context">The context for which to create binding metadata.</param>
        public void CreateBindingMetadata(BindingMetadataProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            CreateOptionSnapshot();

            if (!Options.Route.IsEnabled)
            {
                return;
            }

            // Action and handler parameters are named by the routing conventions
            var containerType = context.Key.MetadataKind switch
            {
                ModelMetadataKind.Property => context.Key.ContainerType,
                ModelMetadataKind.Parameter => (context.Key.ParameterInfo?.Member as ConstructorInfo)?.DeclaringType,
                _ => null,
            };

            if (containerType == null || !complexTypes.TryGet(containerType, out var isRazorPage))
            {
                return;
            }

            var bindingSource = context.BindingMetadata.BindingSource;
            if (bindingSource == BindingSource.Body || bindingSource == BindingSource.Services)
            {
                return;
            }

            var bindingContext = BindingDescriptor.GetBindingContext(context);
            var preserveExplicitNames = isRazorPage
                ? Options.Route.RazorPages.PreserveExplicitBindingNames
                : Options.Route.Controllers.PreserveExplicitBindingNames;

            if (BindingDescriptor.HasFixedName(bindingContext, preserveExplicitNames)
                || string.IsNullOrEmpty(bindingContext.ModelName))
            {
                return;
            }

            var transformed = Options.Route.GetCaseConverter().Convert(bindingContext.ModelName);
            context.BindingMetadata.BinderModelName = transformed;

            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogBindingMetadataDebug(
                    "Transform",
                    context.Key.MetadataKind.ToString(),
                    $"{containerType.Name}.{bindingContext.Name} => {transformed}",
                    "Apply binder model name.");
            }
        }
    }
}
