using Microsoft.AspNetCore.Mvc;

namespace AspNetConventions.Tests.Integration;

// Every name has two words, so it is written differently in each casing style
public class RulesProbeAccount
{
    public string UserName { get; set; } = "the-user";

    public string PasswordHash { get; set; } = "the-hash";

    public string DisplayName { get; set; } = "the-display";

    public string InternalNotes { get; set; } = "the-notes";

    public string SortKey { get; set; } = "the-key";
}

/// <summary>
/// The rules of <see cref="RulesProbeAccount"/> also apply here, and each <typeparamref name="T"/> is a new type to serialize.
/// </summary>
public sealed class RulesProbeAccount<T> : RulesProbeAccount;

[Route("RulesProbe")]
public sealed class RulesProbeController : ControllerBase
{
    [HttpGet]
    public IActionResult Get([FromServices] RulesProbeAccount account) => Ok(account);
}
