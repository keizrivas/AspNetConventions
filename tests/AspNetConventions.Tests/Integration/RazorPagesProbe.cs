using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AspNetConventions.Tests.Integration;

public class ProbeAddress
{
    public string? StreetName { get; set; }
}

public class ProbeLine
{
    public string? ProductName { get; set; }
}

public class ProbeUserForm
{
    public string? UserName { get; set; }

    public ProbeAddress? HomeAddress { get; set; }

    public List<ProbeLine>? OrderLines { get; set; }

    public override string ToString() => $"{UserName}|{HomeAddress?.StreetName}|{OrderLines?.FirstOrDefault()?.ProductName}";
}

[IgnoreAntiforgeryToken]
public class ProbeFormModel : PageModel
{
    [BindProperty]
    public ProbeUserForm? Form { get; set; }

    public void OnGet() => Form = new() { HomeAddress = new(), OrderLines = [new()] };

    public IActionResult OnPost() => Content($"{Form}");
}

[IgnoreAntiforgeryToken]
public class ProbeListModel : PageModel
{
    [BindProperty]
    public List<ProbeLine>? OrderLines { get; set; }

    public void OnGet() => OrderLines = [new()];

    public IActionResult OnPost() => Content($"{OrderLines?.FirstOrDefault()?.ProductName}");
}

[IgnoreAntiforgeryToken]
[BindProperties(SupportsGet = true)]
public class ProbeBindAllModel : PageModel
{
    public int UserId { get; set; }

    public string? UserName { get; set; }

    public void OnGet()
    {
    }

    public IActionResult OnPost() => Content($"{UserId}|{UserName}");
}

public class ProbeRouteModel : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int UserId { get; set; }

    public IActionResult OnGet(int itemId) => Content($"{UserId}|{itemId}");
}

public class ProbeRange<T>
{
    public T? MinValue { get; set; }
}

public class ProbeRanges
{
    public ProbeRange<int>? IntRange { get; set; }

    public ProbeRange<decimal>? DecimalRange { get; set; }
}

public record ProbePrice(int MinPrice, [ModelBinder(Name = "max_price")] int Max);

public record ProbeProduct(string ItemName, ProbePrice PriceRange);

[IgnoreAntiforgeryToken]
public class ProbeHandlersModel : PageModel
{
    public IActionResult OnGetHeader([FromHeader(Name = "X-Request-Id")] string? requestId) => Content($"{requestId}");

    public IActionResult OnPostForm(ProbeUserForm userForm) => Content($"{userForm}");

    public IActionResult OnPostRanges(ProbeRanges ranges)
        => Content($"{ranges.IntRange?.MinValue}|{ranges.DecimalRange?.MinValue}");

    public IActionResult OnPostRecord(ProbeProduct product)
        => Content($"{product.ItemName}|{product.PriceRange?.MinPrice}|{product.PriceRange?.Max}");
}

public class ProbeFilter
{
    [ModelBinder(Name = "min_price")]
    public int Min { get; set; }

    public int MaxPrice { get; set; }
}

public class ProbeExplicitModel : PageModel
{
    [BindProperty(SupportsGet = true, Name = "user_id")]
    public int UserId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? GroupId { get; set; }

    [BindProperty(SupportsGet = true, Name = "source_device")]
    public string? Source { get; set; }

    [BindProperty(SupportsGet = true)]
    public ProbeFilter? PriceFilter { get; set; }

    public IActionResult OnGet([FromQuery(Name = "sort_by")] string? sortBy, string? pageToken)
        => Content($"{UserId}|{GroupId}|{Source}|{PriceFilter?.Min}|{PriceFilter?.MaxPrice}|{sortBy}|{pageToken}");
}

public class ProbeThrowModel : PageModel
{
    public void OnGet() => throw new KeyNotFoundException("No probe for this key.");

    public IActionResult OnGetData() => throw new KeyNotFoundException("No probe data for this key.");

    public async Task OnGetStartedAsync()
    {
        await Response.WriteAsync("partial");
        await Response.Body.FlushAsync();
        throw ProbeExceptions.Create("domain");
    }

    public IActionResult OnGetCached(bool fail)
    {
        Response.Headers.CacheControl = "public, max-age=60";
        Response.Headers.Location = "/created/1";
        return fail ? throw ProbeExceptions.Create("domain") : Content("ok");
    }

    public IActionResult OnGetNamed(string name) => throw ProbeExceptions.Create(name);
}
