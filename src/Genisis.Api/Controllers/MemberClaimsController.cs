using Genisis.Api.Auth;
using Genisis.Api.Common;
using Genisis.Api.MemberPortal;
using Microsoft.AspNetCore.Mvc;

namespace Genisis.Api.Controllers;

/// <summary>Hospital claims from the member portal that the member paid (new: not in the desktop).</summary>
[Route("api/case/member-claims")]
[RequireAccess(AccessRight.MemberClaims)]
public class MemberClaimsController(MemberClaimService service) : ApiControllerBase
{
    /// <summary>The claims that need work, or all of them.</summary>
    [HttpGet]
    public async Task<ActionResult<List<MemberClaimRow>>> List(bool open = true, string? search = null) => Ok(await service.ListAsync(open, search));

    /// <summary>One claim with its history and documents.</summary>
    [HttpGet("{submissionNo}")]
    public async Task<ActionResult<MemberClaimDetail>> Get(string submissionNo) => Ok(await service.GetAsync(submissionNo));

    /// <summary>A document the member attached, always as a download.</summary>
    [HttpGet("{submissionNo}/documents/{documentId:int}")]
    public async Task<IActionResult> Document(string submissionNo, int documentId)
    {
        var file = await service.DocumentAsync(submissionNo, documentId);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Asks the member for information.</summary>
    [HttpPost("{submissionNo}/ask")]
    public async Task<IActionResult> Ask(string submissionNo, MemberRequestNote request)
    {
        await service.AskAsync(submissionNo, request.Note!, UserCode);
        return Ok(new { message = "The member has been asked." });
    }

    /// <summary>Declines the claim.</summary>
    [HttpPost("{submissionNo}/decline")]
    public async Task<IActionResult> Decline(string submissionNo, MemberRequestNote request)
    {
        await service.DeclineAsync(submissionNo, request.Note!, UserCode);
        return Ok(new { message = "The claim is declined." });
    }

    /// <summary>Links the case registered for the claim.</summary>
    [HttpPut("{submissionNo}/case")]
    public async Task<IActionResult> LinkCase(string submissionNo, MemberRequestCase request)
    {
        await service.LinkCaseAsync(submissionNo, request.CaseNo!, UserCode);
        return Ok(new { message = "The case is linked." });
    }
}
