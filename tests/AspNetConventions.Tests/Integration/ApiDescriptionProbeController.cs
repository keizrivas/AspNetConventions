using Microsoft.AspNetCore.Mvc;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// An [ApiController] used to check that MVC API descriptions are not changed by the Minimal API provider.
/// </summary>
[ApiController]
[Route("ApiDescriptionProbe")]
public sealed class ApiDescriptionProbeController : ControllerBase
{
    [HttpGet("Orders/{orderId:int}")]
    public IActionResult GetOrder(int orderId, [FromQuery] int pageSize = 10) => Ok(new { orderId, pageSize });

    [HttpGet("Files/{rootName}/{*remainingPath}")]
    public IActionResult GetFile(string rootName, string? remainingPath) => Ok(new { rootName, remainingPath });
}
