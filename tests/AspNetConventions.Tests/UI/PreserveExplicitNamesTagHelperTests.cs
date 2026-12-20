using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using AspNetConventions.UI.TagHelpers.FormControls;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace AspNetConventions.Tests.UI;

public class PreserveExplicitNamesTagHelperTests
{
    public sealed class ProbeForm
    {
        [BindProperty(Name = "source_device")]
        public string? DeviceSource { get; set; }

        public string? DeviceOwner { get; set; }

        public ProbeDetails DeviceDetails { get; set; } = new();
    }

    public sealed class ProbeDetails
    {
        [ModelBinder(Name = "serial_no")]
        public string? SerialNumber { get; set; }
    }

    public sealed class OtherProbeForm
    {
        [BindProperty(Name = "OriginDevice")]
        public string? DeviceSource { get; set; }

        [ModelBinder(Name = "Hardware")]
        public ProbeDetails DeviceDetails { get; set; } = new();
    }

    [Fact]
    public void Name_IsNotSharedBetweenModelsWithTheSameExpression()
    {
        var options = new AspNetConventionOptions();
        options.Route.CaseStyle = CasingStyle.KebabCase;

        Assert.Equal("source-device", Render<ProbeForm>(options, isPage: true, "DeviceSource"));
        Assert.Equal("origin-device", Render<OtherProbeForm>(options, isPage: true, "DeviceSource"));

        // Same declaring type, different prefix
        Assert.Equal("device-details.serial-no", Render<ProbeForm>(options, isPage: true, "DeviceDetails.SerialNumber"));
        Assert.Equal("hardware.serial-no", Render<OtherProbeForm>(options, isPage: true, "DeviceDetails.SerialNumber"));
    }

    [Theory]
    [InlineData(true, false, true, "source_device", "device-owner", "device-details.serial_no")]
    [InlineData(true, true, false, "source-device", "device-owner", "device-details.serial-no")]
    [InlineData(false, true, false, "source_device", "device-owner", "device-details.serial_no")]
    [InlineData(false, false, true, "source-device", "device-owner", "device-details.serial-no")]
    public void Name_FollowsTheOptionOfTheRenderingEndpoint(
        bool isPage, bool controllers, bool razorPages, string expectedExplicit, string expectedImplicit, string expectedNested)
    {
        var options = new AspNetConventionOptions();
        options.Route.CaseStyle = CasingStyle.KebabCase;
        options.Route.Controllers.PreserveExplicitBindingNames = controllers;
        options.Route.RazorPages.PreserveExplicitBindingNames = razorPages;

        Assert.Equal(expectedExplicit, Render<ProbeForm>(options, isPage, "DeviceSource"));
        Assert.Equal(expectedImplicit, Render<ProbeForm>(options, isPage, "DeviceOwner"));
        Assert.Equal(expectedNested, Render<ProbeForm>(options, isPage, "DeviceDetails.SerialNumber"));
    }

    private static string? Render<TModel>(AspNetConventionOptions options, bool isPage, string expression)
        where TModel : new()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMvcCore();
        using var provider = services.BuildServiceProvider();
        var metadataProvider = provider.GetRequiredService<IModelMetadataProvider>();

        var explorer = metadataProvider.GetModelExplorerForType(typeof(TModel), new TModel());
        foreach (var part in expression.Split('.'))
        {
            explorer = explorer.GetExplorerForProperty(part);
        }

        var tagHelper = new InputTagHelper(Options.Create(options))
        {
            ForModel = new ModelExpression(expression, explorer),
            ViewContext = new ViewContext
            {
                ActionDescriptor = isPage ? new CompiledPageActionDescriptor() : new ActionDescriptor(),
                ViewData = new ViewDataDictionary<TModel>(metadataProvider, new ModelStateDictionary()),
            },
        };

        var output = new TagHelperOutput(
            "input", [], (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        output.Attributes.Add("name", expression);

        tagHelper.Process(new TagHelperContext("input", [], new Dictionary<object, object>(), "id"), output);

        return output.Attributes["name"].Value.ToString();
    }
}
