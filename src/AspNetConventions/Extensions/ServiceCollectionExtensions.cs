using System;
using AspNetConventions.Configuration.Options;
using AspNetConventions.Routing.Transformation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AspNetConventions.Extensions
{
    /// <summary>
    /// Provides internal service registration helpers shared by the MVC and Minimal API entry points.
    /// </summary>
    internal static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Decorates the registered <see cref="LinkGenerator"/> with <see cref="ConventionLinkGenerator"/>.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <param name="includeMvcParameterNames">
        /// Whether to also map values to MVC and Razor Pages parameter names, which are converted with the
        /// application-wide <see cref="AspNetConventionOptions"/>. Once enabled, it stays enabled.
        /// </param>
        /// <returns>The same service collection.</returns>
        /// <remarks>
        /// Safe to call more than once: the link generator is decorated only once.
        /// Routing services are added first, so a <see cref="LinkGenerator"/> registration is always present.
        /// </remarks>
        internal static IServiceCollection AddConventionLinkGenerator(
            this IServiceCollection services,
            bool includeMvcParameterNames)
        {
            services.AddRouting();

            for (var i = services.Count - 1; i >= 0; i--)
            {
                var descriptor = services[i];
                if (descriptor.ServiceType != typeof(LinkGenerator) || descriptor.IsKeyedService)
                {
                    continue;
                }

                // Already decorated
                if (descriptor.ImplementationFactory?.Target is ConventionLinkGeneratorFactory existing)
                {
                    existing.IncludeMvcParameterNames |= includeMvcParameterNames;
                    return services;
                }

                var factory = new ConventionLinkGeneratorFactory(descriptor)
                {
                    IncludeMvcParameterNames = includeMvcParameterNames,
                };

                services[i] = ServiceDescriptor.Singleton<LinkGenerator>(factory.Create);
                return services;
            }

            return services;
        }

        /// <summary>
        /// Creates the decorated link generator from the original service registration.
        /// </summary>
        private sealed class ConventionLinkGeneratorFactory(ServiceDescriptor descriptor)
        {
            public bool IncludeMvcParameterNames { get; set; }

            public ConventionLinkGenerator Create(IServiceProvider serviceProvider)
            {
                var inner = (LinkGenerator)(descriptor.ImplementationInstance
                    ?? descriptor.ImplementationFactory?.Invoke(serviceProvider)
                    ?? ActivatorUtilities.CreateInstance(serviceProvider, descriptor.ImplementationType!));

                return new ConventionLinkGenerator(
                    inner,
                    serviceProvider,
                    serviceProvider.GetRequiredService<EndpointDataSource>(),
                    IncludeMvcParameterNames
                        ? serviceProvider.GetRequiredService<IOptions<AspNetConventionOptions>>()
                        : null);
            }
        }
    }
}
