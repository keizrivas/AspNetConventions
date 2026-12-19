using AspNetConventions.Configuration.Options;
using AspNetConventions.Core.Enums;
using AspNetConventions.UI.TagHelpers.FormControls;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;
using Xunit;

namespace AspNetConventions.Tests.UI;

public class InputTagHelperTests
{
    public sealed class CheckoutPage
    {
        public CheckoutForm Form { get; set; } = new();
    }

    public sealed class CheckoutForm
    {
        public bool AcceptsMarketingEmail { get; set; }
    }

    private const string OriginalName = "Form.AcceptsMarketingEmail";
    private const string TransformedName = "form.accepts-marketing-email";

    private static (InputTagHelper TagHelper, ViewContext ViewContext) CreateTagHelper()
    {
        var metadataProvider = new EmptyModelMetadataProvider();
        var model = new CheckoutPage();

        var viewContext = new ViewContext
        {
            ViewData = new ViewDataDictionary<CheckoutPage>(metadataProvider, new ModelStateDictionary()) { Model = model },
            FormContext = new FormContext { CanRenderAtEndOfForm = true },
        };

        var explorer = metadataProvider
            .GetModelExplorerForType(typeof(CheckoutPage), model)
            .GetExplorerForProperty(nameof(CheckoutPage.Form))
            .GetExplorerForProperty(nameof(CheckoutForm.AcceptsMarketingEmail));

        var options = new AspNetConventionOptions();
        options.Route.CaseStyle = CasingStyle.KebabCase;

        var tagHelper = new InputTagHelper(Options.Create(options))
        {
            ForModel = new ModelExpression(OriginalName, explorer),
            ViewContext = viewContext,
        };

        return (tagHelper, viewContext);
    }

    private static TagHelperOutput CreateCheckboxOutput()
    {
        var output = new TagHelperOutput(
            "input",
            [],
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        output.Attributes.Add("type", "checkbox");
        output.Attributes.Add("name", OriginalName);
        return output;
    }

    private static TagHelperContext CreateContext()
        => new("input", [], new Dictionary<object, object>(), Guid.NewGuid().ToString("N"));

    private static TagBuilder CreateHiddenInput()
    {
        var hidden = new TagBuilder("input") { TagRenderMode = TagRenderMode.SelfClosing };
        hidden.MergeAttribute("name", OriginalName);
        hidden.MergeAttribute("type", "hidden");
        hidden.MergeAttribute("value", "false");
        return hidden;
    }

    [Fact]
    public void Checkbox_HiddenInputAtEndOfForm_IsRenamed()
    {
        var (tagHelper, viewContext) = CreateTagHelper();
        var hidden = CreateHiddenInput();
        viewContext.FormContext.EndOfFormContent.Add(hidden);

        var output = CreateCheckboxOutput();
        tagHelper.Process(CreateContext(), output);

        Assert.Equal(TransformedName, output.Attributes["name"].Value);
        Assert.Equal(TransformedName, hidden.Attributes["name"]);
    }

    [Fact]
    public void Checkbox_InlineHiddenInput_IsRenamed()
    {
        var (tagHelper, _) = CreateTagHelper();
        var output = CreateCheckboxOutput();
        output.PostElement.SetHtmlContent($"<input name=\"{OriginalName}\" type=\"hidden\" value=\"false\" />");

        tagHelper.Process(CreateContext(), output);

        Assert.Equal(
            $"<input name=\"{TransformedName}\" type=\"hidden\" value=\"false\" />",
            output.PostElement.GetContent());
    }

    public sealed class PropertyPage
    {
        public Building Home { get; set; } = new();
    }

    public sealed class Building
    {
        public BuildingAddress Address { get; set; } = new();
    }

    public sealed class BuildingAddress
    {
        public Unit Home { get; set; } = new();
    }

    public sealed class Unit
    {
        public string? StreetName { get; set; }
    }

    [Fact]
    public void NestedName_WithRepeatedSegment_KeepsEverySegment()
    {
        const string originalName = "Home.Address.Home.StreetName";

        var metadataProvider = new EmptyModelMetadataProvider();
        var model = new PropertyPage();
        var explorer = metadataProvider
            .GetModelExplorerForType(typeof(PropertyPage), model)
            .GetExplorerForProperty(nameof(PropertyPage.Home))
            .GetExplorerForProperty(nameof(Building.Address))
            .GetExplorerForProperty(nameof(BuildingAddress.Home))
            .GetExplorerForProperty(nameof(Unit.StreetName));

        var options = new AspNetConventionOptions();
        options.Route.CaseStyle = CasingStyle.KebabCase;

        var tagHelper = new InputTagHelper(Options.Create(options))
        {
            ForModel = new ModelExpression(originalName, explorer),
            ViewContext = new ViewContext
            {
                ViewData = new ViewDataDictionary<PropertyPage>(metadataProvider, new ModelStateDictionary()) { Model = model },
            },
        };

        var output = new TagHelperOutput(
            "input",
            [],
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        output.Attributes.Add("type", "text");
        output.Attributes.Add("name", originalName);

        tagHelper.Process(CreateContext(), output);

        Assert.Equal("home.address.home.street-name", output.Attributes["name"].Value);
    }
}
