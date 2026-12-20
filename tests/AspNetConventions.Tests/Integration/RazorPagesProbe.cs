using AspNetConventions.Tests.Integration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Razor.Hosting;

// What the Razor compiler emits for a page, written by hand so this project needs no .cshtml files
[assembly: RazorCompiledItem(typeof(PreservedProbePage), "mvc.1.0.razor-page", "/Pages/PreservedProbe.cshtml")]
[assembly: RazorCompiledItem(typeof(ConvertedProbePage), "mvc.1.0.razor-page", "/Pages/ConvertedProbe.cshtml")]
[assembly: RazorCompiledItem(typeof(ControllersOnlyProbePage), "mvc.1.0.razor-page", "/Pages/ControllersOnlyProbe.cshtml")]

namespace AspNetConventions.Tests.Integration;

public abstract class ProbePage<TModel> : Page
{
    public TModel Model => (TModel)ViewContext.ViewData.Model!;

    public override Task ExecuteAsync() => Task.CompletedTask;
}

[RazorCompiledItemMetadata("RouteTemplate", "{user_id:int}/{groupId?}")]
public class PreservedProbePage : ProbePage<PreservedProbeModel>;

[RazorCompiledItemMetadata("RouteTemplate", "{user_id:int}/{groupId?}")]
public class ConvertedProbePage : ProbePage<ConvertedProbeModel>;

[RazorCompiledItemMetadata("RouteTemplate", "{user_id:int}/{groupId?}")]
public class ControllersOnlyProbePage : ProbePage<ControllersOnlyProbeModel>;

public abstract class ProbeModel<TFilter> : PageModel
    where TFilter : class, IProbeFilter
{
    [BindProperty(SupportsGet = true, Name = "user_id")]
    public int UserId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? GroupId { get; set; }

    [BindProperty(SupportsGet = true, Name = "source_device")]
    public string? Source { get; set; }

    [BindProperty(SupportsGet = true)]
    public TFilter? ProbeFilter { get; set; }

    public IActionResult OnGet([FromQuery(Name = "sort_by")] string? sortBy, string? pageToken)
        => Content($"{UserId}|{GroupId}|{Source}|{ProbeFilter?.Min}|{ProbeFilter?.MaxPrice}|{sortBy}|{pageToken}");
}

public interface IProbeFilter
{
    int Min { get; }

    int MaxPrice { get; }
}

public class PreservedProbeModel : ProbeModel<PreservedProbeFilter>;

public class ConvertedProbeModel : ProbeModel<ConvertedProbeFilter>;

public class ControllersOnlyProbeModel : ProbeModel<ControllersOnlyProbeFilter>;

// Binding metadata is cached per type for the whole process, so each configuration needs its own types
public class PreservedProbeFilter : IProbeFilter
{
    [ModelBinder(Name = "min_price")]
    public int Min { get; set; }

    public int MaxPrice { get; set; }
}

public class ConvertedProbeFilter : IProbeFilter
{
    [ModelBinder(Name = "min_price")]
    public int Min { get; set; }

    public int MaxPrice { get; set; }
}

public class ControllersOnlyProbeFilter : IProbeFilter
{
    [ModelBinder(Name = "min_price")]
    public int Min { get; set; }

    public int MaxPrice { get; set; }
}
