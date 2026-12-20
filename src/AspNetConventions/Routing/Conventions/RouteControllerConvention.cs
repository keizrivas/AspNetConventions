using System;
using System.Collections.Generic;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Abstractions.Models;
using AspNetConventions.Routing.ModelBinding;
using AspNetConventions.Routing.Models;
using AspNetConventions.Routing.Parsers;
using AspNetConventions.Routing.Transformation;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Routing.Conventions
{
    /// <summary>
    /// Applies route naming and parameter conventions to controllers and actions based on the configured ASP.NET
    /// conventions options.
    /// </summary>
    /// <param name="options">The options used to configure conventions.</param>
    /// <param name="complexTypes">The registry that receives the complex types bound by each controller.</param>
    /// <remarks>
    /// This convention is intended for use with ASP.NET Core applications to standardize route
    /// templates and parameter names according to project-wide settings.
    /// </remarks>
    internal sealed class RouteControllerConvention(
        IOptions<AspNetConventionOptions> options,
        ComplexTypeRegistry? complexTypes = null) : ConventionOptions(options), IControllerModelConvention
    {
        public void Apply(ControllerModel controller)
        {
            // Setup options
            CreateOptionSnapshot();

            // Check if routing conventions are enabled
            if (!Options.Route.IsEnabled || !Options.Route.Controllers.IsEnabled)
            {
                return;
            }

            // Skip excluded controllers and areas
            controller.RouteValues.TryGetValue("area", out var area);
            if (Options.Route.Controllers.IsExcluded(controller.ControllerName, area))
            {
                return;
            }

            RegisterComplexTypes(controller);

            // Snapshot the original controller template before any mutation, matching
            // GetRouteTemplate's logic of using the first selector with a non-null AttributeRouteModel.
            string? originalControllerTemplate = null;
            for (int i = 0; i < controller.Selectors.Count; i++)
            {
                if (controller.Selectors[i].AttributeRouteModel != null)
                {
                    originalControllerTemplate = controller.Selectors[i].AttributeRouteModel!.Template;
                    break;
                }
            }

            // The controller route and its properties are shared by every action, so their names are decided first
            var names = new ParameterNames(Options);
            var controllerParameters = GetControllerParameters(controller);
            FindSharedUnchangedNames(controller, controllerParameters, names);

            // Apply controller conventions once, before iterating actions, so subsequent
            // action iterations do not see a partially-transformed controller template.
            ApplyConventionToController(controller, names);
            ApplyPropertyBinding(controller, names);

            foreach (var action in controller.Actions)
            {
                // Set up route parameter transformer for this action
                action.RouteParameterTransformer = new RouteTokenTransformer(options);

                var actionNames = GetActionNames(action, names);
                var isBound = false;

                foreach (var selector in action.Selectors)
                {
                    if (!CanTransform(selector.AttributeRouteModel?.Template))
                    {
                        continue;
                    }

                    var model = RouteModelContext.FromMvcAction(selector, action);

                    // Reconstruct the baseTemplate from the snapshotted original controller template
                    // so that BeforeRouteTransform always receives the pre-transformation combined route.
                    var baseTemplate = GetOriginalCombinedTemplate(originalControllerTemplate, selector.AttributeRouteModel!)
                        ?? string.Empty;

                    Options.Route.Hooks.BeforeRouteTransform?.Invoke(baseTemplate, model);

                    // Parameters are named once, even if the action has several routes
                    if (!isBound)
                    {
                        ApplyParameterBinding(model, actionNames);
                        isBound = true;
                    }

                    ApplyConventionToSelector(model, actionNames);

                    var newTemplate = RouteTransformer.GetRouteTemplate(model) ?? string.Empty;
                    Options.Route.Hooks.AfterRouteTransform?.Invoke(newTemplate, baseTemplate, model);
                }

                // The action has no route of its own, such as a plain [HttpGet], and uses the one of the controller.
                // Conventional routes are not transformed, so neither are the parameters of their actions.
                if (!isBound && originalControllerTemplate != null && action.Selectors.Count > 0)
                {
                    ApplyParameterBinding(RouteModelContext.FromMvcAction(action.Selectors[0], action), actionNames);
                }
            }
        }

        private bool CanTransform(string? template)
        {
            return !string.IsNullOrWhiteSpace(template)
                && template.Length <= Options.Route.MaxRouteTemplateLength;
        }

        /// <summary>
        /// Registers the complex types bound by the controller, so their property names are transformed.
        /// </summary>
        private void RegisterComplexTypes(ControllerModel controller)
        {
            if (complexTypes == null)
            {
                return;
            }

            foreach (var property in controller.ControllerProperties)
            {
                var bindingContext = BindingDescriptor.GetBindingContext(property);
                if (IsTransformableProperty(bindingContext))
                {
                    complexTypes.Register(bindingContext.ModelType, isRazorPage: false);
                }
            }

            foreach (var action in controller.Actions)
            {
                foreach (var parameter in action.Parameters)
                {
                    var bindingContext = BindingDescriptor.GetBindingContext(parameter);

                    // Without a binding source, the parameter is bound from the form, route or query string:
                    // [ApiController] has already set the source of the ones inferred from the body.
                    if (bindingContext.IsBindable
                        && bindingContext.BindingSource != BindingSource.Body
                        && bindingContext.BindingSource != BindingSource.Services)
                    {
                        complexTypes.Register(bindingContext.ModelType, isRazorPage: false);
                    }
                }
            }
        }

        private static bool IsTransformableProperty(BindingContext bindingContext)
        {
            return bindingContext.IsBindable
                && bindingContext.BindingSource != BindingSource.Body
                && bindingContext.BindingSource != BindingSource.Services;
        }

        private static bool CanBindFromRoute(BindingContext bindingContext)
        {
            return bindingContext.BindingSource?.CanAcceptDataFrom(BindingSource.Path) != false;
        }

        /// <summary>
        /// Gets the names of the parameters declared in the routes of the controller itself.
        /// </summary>
        private static HashSet<string> GetControllerParameters(ControllerModel controller)
        {
            var parameters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var selector in controller.Selectors)
            {
                if (selector.AttributeRouteModel?.Template is { } template)
                {
                    parameters.UnionWith(RouteParameterPatterns.GetParameterNames(template));
                }
            }

            return parameters;
        }

        /// <summary>
        /// Finds the names shared by several actions that keep their original form. One action keeping the name is
        /// enough, because the controller route and the controller properties can't have a name for each action.
        /// </summary>
        private void FindSharedUnchangedNames(
            ControllerModel controller,
            HashSet<string> controllerParameters,
            ParameterNames names)
        {
            if (!Options.Route.Controllers.TransformParameterNames)
            {
                return;
            }

            var preserveExplicit = Options.Route.Controllers.PreserveExplicitBindingNames;
            var sharedNames = new HashSet<string>(controllerParameters, StringComparer.OrdinalIgnoreCase);

            foreach (var property in controller.ControllerProperties)
            {
                var bindingContext = BindingDescriptor.GetBindingContext(property);
                if (!IsTransformableProperty(bindingContext) || !CanBindFromRoute(bindingContext))
                {
                    continue;
                }

                sharedNames.Add(bindingContext.ModelName);
                if (BindingDescriptor.HasFixedName(bindingContext, preserveExplicit))
                {
                    names.Unchanged.Add(bindingContext.ModelName);
                }
            }

            if (sharedNames.Count == 0)
            {
                return;
            }

            foreach (var action in controller.Actions)
            {
                foreach (var parameter in action.Parameters)
                {
                    var bindingContext = BindingDescriptor.GetBindingContext(parameter);
                    if (CanBindFromRoute(bindingContext)
                        && sharedNames.Contains(bindingContext.ModelName)
                        && BindingDescriptor.HasFixedName(bindingContext, preserveExplicit))
                    {
                        names.Unchanged.Add(bindingContext.ModelName);
                    }
                }

                foreach (var selector in action.Selectors)
                {
                    var model = RouteModelContext.FromMvcAction(selector, action);
                    var template = selector.AttributeRouteModel?.Template ?? string.Empty;
                    var actionParameters = RouteParameterPatterns.GetParameterNames(template);

                    foreach (var name in sharedNames)
                    {
                        var isActionParameter = actionParameters.Contains(name);
                        if (!isActionParameter && !controllerParameters.Contains(name))
                        {
                            continue;
                        }

                        if ((isActionParameter && !CanTransform(template)) || !names.ShouldTransform(model, name))
                        {
                            names.Unchanged.Add(name);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Gets the naming decisions of an action: the shared ones plus the explicit names it preserves and the
        /// parameters of routes that are too long to be transformed.
        /// </summary>
        private ParameterNames GetActionNames(ActionModel action, ParameterNames sharedNames)
        {
            var names = sharedNames.Clone();

            foreach (var parameter in action.Parameters)
            {
                var bindingContext = BindingDescriptor.GetBindingContext(parameter);
                if (CanBindFromRoute(bindingContext)
                    && BindingDescriptor.HasFixedName(bindingContext, Options.Route.Controllers.PreserveExplicitBindingNames))
                {
                    names.Unchanged.Add(bindingContext.ModelName);
                }
            }

            foreach (var selector in action.Selectors)
            {
                var template = selector.AttributeRouteModel?.Template;
                if (!string.IsNullOrWhiteSpace(template) && !CanTransform(template))
                {
                    names.Unchanged.UnionWith(RouteParameterPatterns.GetParameterNames(template));
                }
            }

            return names;
        }

        /// <summary>
        /// Combines the original (pre-mutation) controller template with the action selector template,
        /// mirroring the logic in <see cref="RouteTransformer.GetRouteTemplate"/> but using a snapshot
        /// of the controller template so hooks always receive the untransformed combined route.
        /// </summary>
        private static string? GetOriginalCombinedTemplate(string? originalControllerTemplate, AttributeRouteModel actionRoute)
        {
            if (string.IsNullOrWhiteSpace(originalControllerTemplate))
            {
                return actionRoute.Template;
            }

            var originalBase = new AttributeRouteModel { Template = originalControllerTemplate };
            return AttributeRouteModel.CombineAttributeRouteModel(originalBase, actionRoute)?.Template;
        }

        /// <summary>
        /// Applies conventions to the specified controller model.
        /// </summary>
        /// <param name="controller">The controller model to which the conventions are applied.</param>
        /// <param name="names">The naming decisions shared by the controller actions.</param>
        private void ApplyConventionToController(ControllerModel controller, ParameterNames names)
        {
            var prefix = NormalizeRoutePrefix(Options.Route.Controllers.RoutePrefix);
            var caseConverter = Options.Route.GetCaseConverter();

            // Transform controller route templates
            foreach (var selector in controller.Selectors)
            {
                var template = selector.AttributeRouteModel?.Template;
                if (selector.AttributeRouteModel == null || string.IsNullOrWhiteSpace(template))
                {
                    continue;
                }

                if (Options.Route.Controllers.TransformParameterNames)
                {
                    template = RouteTransformer.RenameRouteParameters(
                        template,
                        name => names.Unchanged.Contains(name) ? name : caseConverter.Convert(name));
                }

                if (prefix.Length > 0 && !IsAbsoluteTemplate(template))
                {
                    template = $"{prefix}/{template}";
                }

                selector.AttributeRouteModel.Template = RouteTransformer.TransformRouteTemplate(template, caseConverter);
            }
        }

        /// <summary>
        /// Applies parameter name transformation to the bound properties of the controller.
        /// </summary>
        /// <param name="controller">The controller model.</param>
        /// <param name="names">The naming decisions shared by the controller actions.</param>
        private void ApplyPropertyBinding(ControllerModel controller, ParameterNames names)
        {
            if (!Options.Route.Controllers.TransformParameterNames)
            {
                return;
            }

            foreach (var property in controller.ControllerProperties)
            {
                var bindingContext = BindingDescriptor.GetBindingContext(property);
                if (IsTransformableProperty(bindingContext)
                    && !names.Unchanged.Contains(bindingContext.ModelName)
                    && !BindingDescriptor.HasFixedName(bindingContext, Options.Route.Controllers.PreserveExplicitBindingNames))
                {
                    BindingDescriptor.SetTransformedName(property, bindingContext, Options.Route.GetCaseConverter());
                }
            }
        }

        /// <summary>
        /// Applies route and parameter transformation conventions to a route of an action.
        /// </summary>
        /// <param name="modelContext">Route model data</param>
        /// <param name="names">The naming decisions of the action.</param>
        private void ApplyConventionToSelector(RouteModelContext modelContext, ParameterNames names)
        {
            var route = modelContext.Selector!.AttributeRouteModel!;
            var template = route.Template!;
            var caseConverter = Options.Route.GetCaseConverter();

            // Replace [action] token before TransformRouteTemplate runs so that prefix/suffix
            // stripping has access to the original action name and excluded-action context.
            if (template.Contains("[action]", StringComparison.OrdinalIgnoreCase))
            {
                var actionName = StripActionPrefixesAndSuffixes(modelContext.Action!.ActionName);
                var converted = caseConverter.Convert(actionName);
                template = template.Replace("[action]", converted, StringComparison.OrdinalIgnoreCase);
            }

            // Transform action route
            template = RouteTransformer.TransformRouteTemplate(template, caseConverter);

            // Transform parameters in route
            if (Options.Route.Controllers.TransformParameterNames)
            {
                template = RouteTransformer.RenameRouteParameters(
                    template,
                    name => names.ShouldTransform(modelContext, name) ? caseConverter.Convert(name) : name);
            }

            route.Template = template;
        }

        /// <summary>
        /// Applies parameter name transformation and binding information to the parameters of the
        /// specified action model.
        /// </summary>
        /// <param name="modelContext">Route model data</param>
        /// <param name="names">The naming decisions of the action.</param>
        private void ApplyParameterBinding(RouteModelContext modelContext, ParameterNames names)
        {
            if (!Options.Route.Controllers.TransformParameterNames)
            {
                return;
            }

            foreach (var param in modelContext.Action!.Parameters)
            {
                var bindingContext = BindingDescriptor.GetBindingContext(param);

                // Body and service parameters are not looked up by name in the request
                if (bindingContext.BindingSource == BindingSource.Body
                    || bindingContext.BindingSource == BindingSource.Services)
                {
                    continue;
                }

                // Skip if should not set binder model name
                if (!BindingDescriptor.ShouldSetBinderModelName(bindingContext, out var name)
                    || BindingDescriptor.HasFixedName(bindingContext, Options.Route.Controllers.PreserveExplicitBindingNames))
                {
                    continue;
                }

                if (names.ShouldTransform(modelContext, name))
                {
                    BindingDescriptor.SetTransformedName(param, bindingContext, Options.Route.GetCaseConverter());
                }
            }
        }

        /// <summary>
        /// Decides which parameter names are transformed, so a route parameter and the member bound from it always
        /// have the same name.
        /// </summary>
        private sealed class ParameterNames(AspNetConventionOptions options)
        {
            private readonly Dictionary<(ActionModel Action, string Name), bool> _hookResults = [];

            /// <summary>
            /// Gets the names that keep their original form.
            /// </summary>
            public HashSet<string> Unchanged { get; } = new(StringComparer.OrdinalIgnoreCase);

            public bool ShouldTransform(RouteModelContext modelContext, string name)
            {
                if (Unchanged.Contains(name))
                {
                    return false;
                }

                var hook = options.Route.Hooks.ShouldTransformParameter;
                if (hook == null)
                {
                    return true;
                }

                var key = (modelContext.Action!, name);
                if (!_hookResults.TryGetValue(key, out var result))
                {
                    result = hook.Invoke(new RouteParameterContext(modelContext, name));
                    _hookResults[key] = result;
                }

                return result;
            }

            public ParameterNames Clone()
            {
                var clone = new ParameterNames(options);
                clone.Unchanged.UnionWith(Unchanged);
                foreach (var (key, value) in _hookResults)
                {
                    clone._hookResults[key] = value;
                }

                return clone;
            }
        }

        private string StripActionPrefixesAndSuffixes(string actionName)
        {
            foreach (var prefix in Options.Route.Controllers.RemoveActionPrefixes)
            {
                if (actionName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    actionName = actionName[prefix.Length..];
                    break;
                }
            }

            foreach (var suffix in Options.Route.Controllers.RemoveActionSuffixes)
            {
                if (actionName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    actionName = actionName[..^suffix.Length];
                    break;
                }
            }

            return actionName;
        }

        private static string NormalizeRoutePrefix(string? prefix)
        {
            return string.IsNullOrWhiteSpace(prefix) ?
                string.Empty :
                prefix.Trim().Trim('/');
        }

        private static bool IsAbsoluteTemplate(string template)
        {
            return template.StartsWith('/') || template.StartsWith("~/", StringComparison.Ordinal);
        }
    }
}
