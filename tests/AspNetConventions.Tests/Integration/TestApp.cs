using AspNetConventions.Configuration.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// Builds a <see cref="WebApplication"/> on a <see cref="TestServer"/> for end-to-end tests.
/// </summary>
internal static class TestApp
{
    public static async Task<WebApplication> StartAsync(
        Action<WebApplicationBuilder>? configureServices,
        Action<WebApplication> configureApp,
        string environment = "Production")
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment,
        });

        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        configureServices?.Invoke(builder);

        var app = builder.Build();
        configureApp(app);

        await app.StartAsync();
        return app;
    }

    /// <summary>
    /// Adds MVC controllers from this test assembly with AspNetConventions.
    /// </summary>
    public static void AddControllersWithConventions(
        this WebApplicationBuilder builder,
        Action<AspNetConventionOptions>? configure = null)
    {
        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(TestApp).Assembly)
            .AddAspNetConventions(configure);
    }
}
