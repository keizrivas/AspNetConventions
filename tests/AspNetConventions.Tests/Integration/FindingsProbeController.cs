using System.Net;
using AspNetConventions.ExceptionHandling.Mappers;
using AspNetConventions.ExceptionHandling.Models;
using AspNetConventions.Http;
using AspNetConventions.Http.Services;
using Microsoft.AspNetCore.Mvc;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// MVC endpoints used by the integration tests.
/// </summary>
[Route("FindingsProbe")]
public sealed class FindingsProbeController : ControllerBase
{
    [HttpGet("Users/{userId:int}")]
    public IActionResult GetUser(int userId) => Ok(new { userId });

    // Original-cased route value name, matched to the transformed {user-id} parameter
    [HttpGet("UserLink")]
    public IActionResult GetUserLink() => Ok(Url.Action(nameof(GetUser), new { UserId = 5 }));

    [HttpGet("Teapot")]
    public IActionResult Teapot() => throw new TeapotException();

    [HttpGet("TaskCancelled")]
    public IActionResult TaskCancelled() => throw new TaskCanceledException("Task was cancelled.");

    [HttpGet("InsufficientFunds")]
    public IActionResult InsufficientFunds() => throw new InsufficientFundsException(150m, 100m);

    [HttpGet("InvalidNumber")]
    public IActionResult InvalidNumber() => Ok(new { Value = double.NaN });

    [HttpGet("ArgumentNull")]
    public IActionResult ArgumentNull() => throw new ArgumentNullException("userIdentifier");

    // Message-only ApiResults overload, returned through the ActionResult conversion
    [HttpGet("BadRequestMessage")]
    public ActionResult BadRequestMessage() => ApiResults.BadRequest("Invalid request parameters.");
}

public sealed class TeapotException() : Exception("I'm a teapot.");

public sealed class InsufficientFundsException(decimal requested, decimal available)
    : Exception("Insufficient funds.")
{
    public decimal RequestedAmount { get; } = requested;

    public decimal AvailableAmount { get; } = available;
}

public sealed class FundsShortfall
{
    public string InternalCode { get; set; } = string.Empty;

    public decimal ShortfallAmount { get; set; }
}

/// <summary>Returns the generic descriptor, so the strongly-typed Value path is exercised.</summary>
public sealed class InsufficientFundsExceptionMapper : ExceptionMapper<InsufficientFundsException>
{
    public override ExceptionDescriptor MapException(InsufficientFundsException exception, RequestDescriptor request)
    {
        return new ExceptionDescriptor<FundsShortfall>
        {
            StatusCode = HttpStatusCode.Conflict,
            Type = "INSUFFICIENT_FUNDS",
            Message = exception.Message,
            Value = new FundsShortfall
            {
                InternalCode = "EX200045",
                ShortfallAmount = exception.RequestedAmount - exception.AvailableAmount,
            },
        };
    }
}

public sealed class TeapotExceptionMapper : ExceptionMapper<TeapotException>
{
    public override ExceptionDescriptor MapException(TeapotException exception, RequestDescriptor httpContext)
    {
        return new ExceptionDescriptor
        {
            StatusCode = (HttpStatusCode)418,
            Type = "TEAPOT",
            Message = exception.Message,
        };
    }
}
