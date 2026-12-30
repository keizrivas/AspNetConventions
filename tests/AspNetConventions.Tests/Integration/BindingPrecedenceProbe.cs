using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AspNetConventions.Tests.Integration;

// These types are only bound here: other tests exclude every page that binds the types of RazorPagesProbe.cs
public sealed class PrecedenceProbeAddress
{
    public string? StreetName { get; set; }
}

public sealed class PrecedenceProbeModel
{
    public int UserId { get; set; }

    public string? UserName { get; set; }

    public PrecedenceProbeAddress? HomeAddress { get; set; }

    public override string ToString() => $"{UserId}|{UserName}|{HomeAddress?.StreetName}";
}

// Without [ApiController], simple parameters are bound from any source
[Route("PrecedenceProbe")]
public sealed class PrecedenceProbeController : ControllerBase
{
    [HttpGet("Show/{userId}")]
    public IActionResult Show(int userId) => Content($"{userId}");

    [HttpPost("Save")]
    public IActionResult Save(string? userName) => Content($"{userName}");

    [HttpGet("RouteModel/{UserId}")]
    public IActionResult RouteModel(PrecedenceProbeModel probeModel) => Content($"{probeModel}");

    [HttpPost("FormModel")]
    public IActionResult FormModel(PrecedenceProbeModel probeModel) => Content($"{probeModel}");

    [HttpGet("Search")]
    public IActionResult Search(PrecedenceProbeModel probeModel, string? sortBy) => Content($"{probeModel}|{sortBy}");

    [HttpGet("FromRoute/{userId?}")]
    public IActionResult ExplicitRoute([FromRoute] int? userId) => Content($"{userId}");

    [HttpGet("FromQuery/{userId}")]
    public IActionResult ExplicitQuery([FromQuery] int? userId) => Content($"{userId}");

    [HttpGet("FromQueryModel")]
    public IActionResult ExplicitQueryModel([FromQuery] PrecedenceProbeModel probeModel) => Content($"{probeModel}");

    [HttpPost("FromForm")]
    public IActionResult ExplicitForm([FromForm] string? userName) => Content($"{userName}");

    [HttpPost("FromFormModel")]
    public IActionResult ExplicitFormModel([FromForm] PrecedenceProbeModel probeModel) => Content($"{probeModel}");
}

[IgnoreAntiforgeryToken]
public class ProbePrecedenceModel : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int UserId { get; set; }

    [BindProperty]
    public string? UserName { get; set; }

    [BindProperty]
    public PrecedenceProbeModel? Form { get; set; }

    public IActionResult OnGet(int itemId, string? sortBy) => Content($"{UserId}|{itemId}|{sortBy}");

    public IActionResult OnPost(string? nickName) => Content($"{UserId}|{UserName}|{nickName}|{Form}");

    public IActionResult OnPostModel(PrecedenceProbeModel userForm) => Content($"{userForm}");

    public IActionResult OnPostExplicit([FromRoute] int itemId, [FromForm] string? nickName, [FromQuery] string? sortBy)
        => Content($"{itemId}|{nickName}|{sortBy}");
}
