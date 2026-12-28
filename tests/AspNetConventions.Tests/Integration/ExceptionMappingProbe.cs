using System.ComponentModel.DataAnnotations;
using System.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AspNetConventions.Tests.Integration;

public class ProbeDomainException(string message) : Exception(message);

public sealed class ProbeDuplicateException(string message) : ProbeDomainException(message);

public sealed class ProbeValidationException(ValidationResult result) : ValidationException(result, null, null);

/// <summary>
/// Creates the exceptions thrown by the exception mapping endpoints.
/// </summary>
internal static class ProbeExceptions
{
    public const string Secret = "secret-detail";

    public static Exception Create(string name) => name switch
    {
        "domain" => new ProbeDomainException(Secret),
        "duplicate" => new ProbeDuplicateException(Secret),
        "argument" => new ArgumentException(Secret),
        "argument-null" => new ArgumentNullException(Secret),
        "argument-range" => new ArgumentOutOfRangeException(Secret),
        "unauthorized" => new UnauthorizedAccessException(Secret),
        "security" => new SecurityException(Secret),
        "key" => new KeyNotFoundException(Secret),
        "file" => new FileNotFoundException(Secret),
        "directory" => new DirectoryNotFoundException(Secret),
        "invalid-operation" => new InvalidOperationException(Secret),
        "too-large" => new BadHttpRequestException(Secret, 413),
        "validation" => new ValidationException(Secret),
        "derived-validation" => new ProbeValidationException(new ValidationResult(Secret, ["Email"])),
        "disposed" => new ObjectDisposedException(Secret),
        _ => new NotSupportedException($"Unknown probe exception '{name}'."),
    };
}

[Route("mapping-probe")]
public sealed class ExceptionMappingProbeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get(string name) => throw ProbeExceptions.Create(name);

    [HttpGet("started")]
    public async Task GetStarted()
    {
        await Response.WriteAsync("partial");
        await Response.Body.FlushAsync();
        throw ProbeExceptions.Create("domain");
    }

    [HttpGet("cached")]
    [ResponseCache(Duration = 60)]
    public IActionResult GetCached(bool fail)
    {
        Response.Headers.Location = "/created/1";
        return fail ? throw ProbeExceptions.Create("domain") : Ok();
    }
}
