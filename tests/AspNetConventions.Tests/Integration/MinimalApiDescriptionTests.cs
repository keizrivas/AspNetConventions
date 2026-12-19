using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using AspNetConventions.Routing.Providers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Constraints;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// Tests that API descriptions (the source of OpenAPI documents) describe renamed Minimal API route
/// parameters under their new names, and that MVC descriptions are left untouched.
/// </summary>
public class MinimalApiDescriptionTests
{
    private static async Task<WebApplication> StartAsync(
        Action<RouteGroupBuilder> map,
        bool addConventionServices = true,
        bool preserveExplicitBindingNames = false)
    {
        return await TestApp.StartAsync(
            builder =>
            {
                builder.Services.AddEndpointsApiExplorer();
                if (addConventionServices)
                {
                    builder.Services.AddAspNetConventions();
                }
            },
            app =>
            {
                var api = app.UseAspNetConventions("api", options =>
                {
                    options.Route.CaseStyle = CasingStyle.KebabCase;
                    options.Route.MinimalApi.TransformRouteParameters = true;
                    options.Route.MinimalApi.PreserveExplicitBindingNames = preserveExplicitBindingNames;
                });

                map(api);
            });
    }

    private static List<ApiDescription> GetDescriptions(WebApplication app)
    {
        return app.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>()
            .ApiDescriptionGroups.Items
            .SelectMany(group => group.Items)
            .ToList();
    }

    private static ApiDescription GetDescription(WebApplication app, string relativePath)
    {
        return Assert.Single(GetDescriptions(app), description => description.RelativePath == relativePath);
    }

    [Fact]
    public async Task PlainParameter_IsDescribedAsPathParameter_WithTransformedName()
    {
        await using var app = await StartAsync(api =>
            api.MapGet("/BrokenBinding/{orderId}", (string? orderId) => Results.Ok(orderId)));

        var description = GetDescription(app, "api/broken-binding/{order-id}");
        var parameter = Assert.Single(description.ParameterDescriptions);

        Assert.Equal("order-id", parameter.Name);
        Assert.Equal(BindingSource.Path, parameter.Source);
        Assert.True(parameter.IsRequired);
        Assert.NotNull(parameter.RouteInfo);
        Assert.False(parameter.RouteInfo!.IsOptional);
    }

    [Fact]
    public async Task ConstrainedParameter_KeepsTypeAndConstraints()
    {
        await using var app = await StartAsync(api =>
            api.MapGet("/Users/{userId:int:min(1)}", (int userId) => Results.Ok(userId)));

        var description = GetDescription(app, "api/users/{user-id:int:min(1)}");
        var parameter = Assert.Single(description.ParameterDescriptions);

        Assert.Equal("user-id", parameter.Name);
        Assert.Equal(BindingSource.Path, parameter.Source);
        Assert.Equal(typeof(int), parameter.Type);
        Assert.Contains(parameter.RouteInfo!.Constraints!, constraint => constraint is IntRouteConstraint);
        Assert.Contains(parameter.RouteInfo.Constraints!, constraint => constraint is MinRouteConstraint);
    }

    [Fact]
    public async Task CatchAllAndOptionalParameters_AreRenamed()
    {
        await using var app = await StartAsync(api =>
        {
            api.MapGet("/FileTree/{rootName}/{*remainingPath}",
                (string rootName, string? remainingPath) => Results.Ok(rootName + remainingPath));
            api.MapGet("/Pages/{pageNumber?}", (int? pageNumber) => Results.Ok(pageNumber));
        });

        var fileTree = Assert.Single(GetDescriptions(app), description =>
            description.RelativePath?.StartsWith("api/file-tree/", StringComparison.Ordinal) == true);
        Assert.Equal(
            ["root-name", "remaining-path"],
            fileTree.ParameterDescriptions.Select(parameter => parameter.Name));
        Assert.All(fileTree.ParameterDescriptions, parameter => Assert.Equal(BindingSource.Path, parameter.Source));

        var pages = GetDescription(app, "api/pages/{page-number?}");
        var pageNumber = Assert.Single(pages.ParameterDescriptions);
        Assert.Equal("page-number", pageNumber.Name);
        Assert.Equal(BindingSource.Path, pageNumber.Source);
        Assert.True(pageNumber.RouteInfo!.IsOptional);
        Assert.False(pageNumber.IsRequired);
    }

    [Fact]
    public async Task AsParametersProperty_IsRenamed()
    {
        await using var app = await StartAsync(api =>
            api.MapGet("/Orders/{orderId}", ([AsParameters] OrderRequest request) => Results.Ok(request.OrderId)));

        var description = GetDescription(app, "api/orders/{order-id}");
        var parameter = Assert.Single(description.ParameterDescriptions);

        Assert.Equal("order-id", parameter.Name);
        Assert.Equal(BindingSource.Path, parameter.Source);
    }

    [Fact]
    public async Task PreservedExplicitBindingName_IsLeftUnchanged()
    {
        await using var app = await StartAsync(
            api => api.MapGet("/GetUserById/{userId}", ([FromRoute(Name = "userId")] int userId) => Results.Ok(userId)),
            preserveExplicitBindingNames: true);

        var description = GetDescription(app, "api/get-user-by-id/{userId}");
        var parameter = Assert.Single(description.ParameterDescriptions);

        Assert.Equal("userId", parameter.Name);
        Assert.Equal(BindingSource.Path, parameter.Source);
    }

    [Fact]
    public async Task QueryAndBodyParameters_AreNotTouched()
    {
        await using var app = await StartAsync(api =>
            api.MapPost("/Orders/{orderId}/Notes",
                (string orderId, [FromQuery(Name = "pageSize")] int pageSize, NoteRequest note) => Results.Ok()));

        var description = GetDescription(app, "api/orders/{order-id}/notes");

        var route = Assert.Single(description.ParameterDescriptions, parameter => parameter.Name == "order-id");
        Assert.Equal(BindingSource.Path, route.Source);

        var query = Assert.Single(description.ParameterDescriptions, parameter => parameter.Name == "pageSize");
        Assert.Equal(BindingSource.Query, query.Source);

        Assert.Single(description.ParameterDescriptions, parameter => parameter.Source == BindingSource.Body);
    }

    [Fact]
    public async Task WithoutConventionServices_AndApiExplorer_StartupFails()
    {
        var exception = await Record.ExceptionAsync(() => StartAsync(
            api => api.MapGet("/BrokenBinding/{orderId}", (string? orderId) => Results.Ok(orderId)),
            addConventionServices: false));

        var invalidOperation = Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains("builder.Services.AddAspNetConventions()", invalidOperation.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutConventionServices_AndWithoutApiExplorer_StartsAndBinds()
    {
        await using var app = await TestApp.StartAsync(
            configureServices: null,
            app =>
            {
                var api = app.UseAspNetConventions("api", options => options.Route.CaseStyle = CasingStyle.KebabCase);
                api.MapGet("/Orders/{orderId}", (string orderId) => Results.Ok(new { orderId }));
            });

        var body = await app.GetTestClient().GetStringAsync(new Uri("/api/orders/42", UriKind.Relative));

        Assert.Contains("\"orderId\":\"42\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutConventionServices_AndTransformDisabled_Starts()
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.Services.AddEndpointsApiExplorer(),
            app =>
            {
                var api = app.UseAspNetConventions("api", options =>
                    options.Route.MinimalApi.TransformRouteParameters = false);
                api.MapGet("/Orders/{orderId}", (string orderId) => Results.Ok(orderId));
            });

        var description = GetDescription(app, "api/orders/{orderId}");
        Assert.Equal("orderId", Assert.Single(description.ParameterDescriptions).Name);
    }

    [Fact]
    public void TransformRouteParameters_IsEnabledByDefault()
    {
        Assert.True(new AspNetConventionOptions().Route.MinimalApi.TransformRouteParameters);
    }

    [Fact]
    public async Task MvcDescriptions_AreIdentical_WithAndWithoutProvider()
    {
        static async Task<List<string>> DescribeMvcAsync(bool removeProvider)
        {
            await using var app = await TestApp.StartAsync(
                builder =>
                {
                    builder.AddControllersWithConventions(options => options.Route.CaseStyle = CasingStyle.KebabCase);
                    builder.Services.AddEndpointsApiExplorer();

                    if (removeProvider)
                    {
                        var descriptor = builder.Services.Single(service =>
                            service.ImplementationType == typeof(ConventionApiDescriptionProvider));
                        builder.Services.Remove(descriptor);
                    }
                },
                app => app.MapControllers());

            return GetDescriptions(app)
                .Where(description => description.RelativePath?.StartsWith("api-description-probe", StringComparison.Ordinal) == true)
                .SelectMany(description => description.ParameterDescriptions.Select(parameter =>
                    $"{description.HttpMethod} {description.RelativePath} {parameter.Name}:{parameter.Source.Id}"))
                .OrderBy(line => line, StringComparer.Ordinal)
                .ToList();
        }

        var withoutProvider = await DescribeMvcAsync(removeProvider: true);
        var withProvider = await DescribeMvcAsync(removeProvider: false);

        Assert.Contains("GET api-description-probe/orders/{order-id} order-id:Path", withProvider);
        Assert.Contains("GET api-description-probe/orders/{order-id} page-size:Query", withProvider);
        Assert.Equal(withoutProvider, withProvider);
    }

    [Fact]
    public async Task ControllersMappedInsideConventionGroup_KeepMvcRoutes()
    {
        await using var app = await TestApp.StartAsync(
            builder => builder.AddControllersWithConventions(options => options.Route.CaseStyle = CasingStyle.KebabCase),
            app =>
            {
                var api = app.UseAspNetConventions("api", (AspNetConventionOptions options) =>
                {
                    options.Route.CaseStyle = CasingStyle.SnakeCase;
                    options.Route.MinimalApi.TransformRouteParameters = true;
                });

                api.MapControllers();
            });

        var patterns = app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .ToList();

        Assert.Contains(patterns, pattern => pattern?.Contains("findings-probe/users/{user-id:int}", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(patterns, pattern => pattern?.Contains("findings_probe", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(patterns, pattern => pattern?.Contains("user_id", StringComparison.Ordinal) == true);
    }

    public record struct OrderRequest(string OrderId);

    public sealed record NoteRequest(string Text);
}
