using Genisis.MemberApi.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Genisis.MemberApi.Portal;

/// <summary>Base of the signed-in controllers. The member number only ever comes from here: the signed token.</summary>
[ApiController]
[Authorize]
public abstract class MemberControllerBase : ControllerBase
{
    /// <summary>The signed-in member.</summary>
    protected string MemberNo => User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? throw new InvalidOperationException("The token has no member.");

    /// <summary>A 404 with a message for the member.</summary>
    protected ObjectResult Missing(string message) => Problem(message, statusCode: StatusCodes.Status404NotFound);
}

/// <summary>Settings the app reads at start, and the health check.</summary>
[ApiController]
[AllowAnonymous]
[Route("api")]
public sealed class ConfigController(IOptions<PortalOptions> options) : ControllerBase
{
    /// <summary>Name, currency and help details.</summary>
    [HttpGet("config")]
    public PortalConfig Config()
    {
        static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
        var portal = options.Value;
        return new PortalConfig(portal.BrandName, portal.Currency, Text(portal.SupportEmail), Text(portal.SupportPhone), portal.MaxDocumentMegabytes);
    }

    /// <summary>The process is up (it does not touch the database).</summary>
    [HttpGet("health")]
    public IActionResult Health() => Ok(new { status = "ok" });
}

/// <summary>Home, Plan and Family.</summary>
[Route("api/me")]
public sealed class MeController(IPortalStore store, BusinessClock clock) : MemberControllerBase
{
    /// <summary>The policy and everyone on it.</summary>
    [HttpGet]
    public async Task<ActionResult<Overview>> Get()
    {
        var today = clock.Today;
        return await store.OverviewAsync(MemberNo, today) is { } found ? new Overview(found.Policy, found.People, today) : Missing("We can’t find your membership. Please contact us.");
    }

    /// <summary>The benefit schedule.</summary>
    [HttpGet("benefits")]
    public async Task<IReadOnlyList<Benefit>> Benefits() => await store.BenefitsAsync(MemberNo, clock.Today);

    /// <summary>The hospitals the member can use.</summary>
    [HttpGet("hospitals")]
    public async Task<IReadOnlyList<Hospital>> Hospitals() => await store.HospitalsAsync(MemberNo, clock.Today);
}

/// <summary>Claims.</summary>
[Route("api/claims")]
public sealed class ClaimsController(IPortalStore store) : MemberControllerBase
{
    /// <summary>Every claim of the family, newest first.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<Claim>> List() => await store.ClaimsAsync(MemberNo);

    /// <summary>One claim with its bill.</summary>
    [HttpGet("{claimNo}")]
    public async Task<ActionResult<ClaimDetail>> Get(string claimNo) =>
        claimNo.Length <= 15 && await store.ClaimAsync(MemberNo, claimNo) is { } claim ? claim : Missing("We can’t find that claim.");
}
