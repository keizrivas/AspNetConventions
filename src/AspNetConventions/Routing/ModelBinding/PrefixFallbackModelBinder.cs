using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AspNetConventions.Routing.ModelBinding
{
    /// <summary>
    /// Binds a complex model or a collection using its transformed name as prefix, or no prefix when the request doesn't have it.
    /// </summary>
    /// <param name="binderFactory">The factory that creates the binder of the model type.</param>
    /// <remarks>
    /// ASP.NET Core does the same for models without a binder name, but a transformed name has to be set as the
    /// binder name, which makes the prefix mandatory.
    /// </remarks>
    internal sealed class PrefixFallbackModelBinder(IModelBinderFactory binderFactory) : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            ArgumentNullException.ThrowIfNull(bindingContext);

            if (!bindingContext.ValueProvider.ContainsPrefix(bindingContext.ModelName))
            {
                bindingContext.ModelName = string.Empty;
            }

            var binder = binderFactory.CreateBinder(new ModelBinderFactoryContext
            {
                Metadata = bindingContext.ModelMetadata,
                CacheToken = bindingContext.ModelMetadata,
            });

            return binder.BindModelAsync(bindingContext);
        }
    }
}
