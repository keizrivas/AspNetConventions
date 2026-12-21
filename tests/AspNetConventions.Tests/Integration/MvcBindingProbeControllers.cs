using Microsoft.AspNetCore.Mvc;

namespace AspNetConventions.Tests.Integration;

[Route("BindingProbe/{tenantId}/Items")]
public sealed class BindingProbeController : ControllerBase
{
    [HttpGet("Get/{itemId:int}")]
    public IActionResult Get(string tenantId, int itemId) => Content($"{tenantId}|{itemId}");

    // Only has the route of the controller
    [HttpGet]
    public IActionResult List(string tenantId, [FromQuery] string? sortBy) => Content($"{tenantId}|{sortBy}");

    [HttpGet("One/{itemId:int}")]
    [HttpGet("Two/{itemId:int}")]
    public IActionResult TwoRoutes([FromRoute] string tenantId, int itemId) => Content($"{tenantId}|{itemId}");
}

[Route("ExplicitBindingProbe/{tenant_id}")]
public sealed class ExplicitBindingProbeController : ControllerBase
{
    [HttpGet("Get")]
    public IActionResult Get([FromRoute(Name = "tenant_id")] string tenant) => Content(tenant);
}

public sealed class PropertyProbeFilter
{
    public string? CategoryName { get; set; }
}

[Route("PropertyProbe")]
public sealed class PropertyProbeController : ControllerBase
{
    [BindProperty(SupportsGet = true)]
    public int UserId { get; set; }

    [FromRoute(Name = "group_id")]
    public int Group { get; set; }

    [BindProperty]
    public PropertyProbeFilter? SearchFilter { get; set; }

    [HttpGet("Show/{UserId:int}/{group_id:int}")]
    public IActionResult Show() => Content($"{UserId}|{Group}");

    [HttpPost("Search")]
    public IActionResult Search() => Content($"{SearchFilter?.CategoryName}");
}

public sealed class BodyProbeRequest
{
    [System.ComponentModel.DataAnnotations.Required]
    public string? Title { get; set; }
}

[ApiController]
[Route("BodyProbe")]
public sealed class BodyProbeController : ControllerBase
{
    [HttpPost]
    public IActionResult Create(BodyProbeRequest newItem) => Content($"{newItem.Title}");

    [HttpPost("Named")]
    public IActionResult CreateNamed(BodyProbeRequest newItem) => Content($"{newItem.Title}");
}

// Uses the conventional route of the application
public sealed class ConventionalProbeController : ControllerBase
{
    public IActionResult Show(int itemId, string? sortBy) => Content($"{itemId}|{sortBy}");
}

public sealed class ViewProbeForm
{
    public string? UserName { get; set; }

    public ProbeAddress? HomeAddress { get; set; }

    public List<ProbeLine>? OrderLines { get; set; }

    [ModelBinder(Name = "source_device")]
    public string? Source { get; set; }
}

[Route("ViewProbe")]
public sealed class ViewProbeController : Controller
{
    [HttpGet("Edit")]
    public IActionResult Edit() => View("~/Views/ViewProbe/Edit.cshtml", new ViewProbeForm { HomeAddress = new(), OrderLines = [new()] });

    [HttpPost("Edit")]
    public IActionResult Edit(ViewProbeForm editForm)
        => Content($"{editForm.UserName}|{editForm.HomeAddress?.StreetName}|{editForm.OrderLines?.FirstOrDefault()?.ProductName}|{editForm.Source}");

    [HttpGet("List")]
    public IActionResult List() => View("~/Views/ViewProbe/List.cshtml", new List<ProbeLine> { new() });

    [HttpPost("List")]
    public IActionResult List(List<ProbeLine> lines) => Content($"{lines.FirstOrDefault()?.ProductName}");
}

public sealed class PlainProbeForm
{
    public string? Title { get; set; }
}

[Route("PlainProbe")]
public sealed class PlainProbeController : ControllerBase
{
    [HttpPost("Save")]
    public IActionResult Save(PlainProbeForm probeForm) => Content($"{probeForm.Title}");
}

[Route("HeaderProbe")]
public sealed class HeaderProbeController : ControllerBase
{
    [HttpGet("Show")]
    public IActionResult Show([FromHeader(Name = "X-Request-Id")] string? requestId) => Content($"{requestId}");
}

[Route("ConstraintProbe")]
public sealed class ConstraintProbeController : ControllerBase
{
    [HttpGet("Path/{*filePath:regex(^A/B$)}")]
    public IActionResult Slash(string filePath) => Content(filePath);

    [HttpGet("Code{itemCode:regex(^[[A-Z]]{{2}}X$)}")]
    public IActionResult Quantifier(string itemCode) => Content(itemCode);
}
