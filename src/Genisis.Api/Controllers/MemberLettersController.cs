using Genisis.Api.Auth;
using Genisis.Api.Common;
using Genisis.Api.MemberPortal;
using Microsoft.AspNetCore.Mvc;

namespace Genisis.Api.Controllers;

/// <summary>Guarantee letter requests from the member portal (new: not in the desktop).</summary>
[Route("api/case/member-letters")]
[RequireAccess(AccessRight.MemberLetters)]
public class MemberLettersController(MemberLetterService service) : ApiControllerBase
{
    /// <summary>The requests that need work, or all of them.</summary>
    [HttpGet]
    public async Task<ActionResult<List<MemberLetterRow>>> List(bool open = true, string? search = null) => Ok(await service.ListAsync(open, search));

    /// <summary>One request with its history and documents.</summary>
    [HttpGet("{requestNo}")]
    public async Task<ActionResult<MemberLetterDetail>> Get(string requestNo) => Ok(await service.GetAsync(requestNo));

    /// <summary>A document the member attached, always as a download.</summary>
    [HttpGet("{requestNo}/documents/{documentId:int}")]
    public async Task<IActionResult> Document(string requestNo, int documentId)
    {
        var file = await service.DocumentAsync(requestNo, documentId);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }

    /// <summary>Asks the member for information.</summary>
    [HttpPost("{requestNo}/ask")]
    public async Task<IActionResult> Ask(string requestNo, MemberLetterNoteRequest request)
    {
        await service.AskAsync(requestNo, request.Note!, UserCode);
        return Ok(new { message = "The member has been asked." });
    }

    /// <summary>Declines the request.</summary>
    [HttpPost("{requestNo}/decline")]
    public async Task<IActionResult> Decline(string requestNo, MemberLetterNoteRequest request)
    {
        await service.DeclineAsync(requestNo, request.Note!, UserCode);
        return Ok(new { message = "The request is declined." });
    }

    /// <summary>Links the case registered for the request.</summary>
    [HttpPut("{requestNo}/case")]
    public async Task<IActionResult> LinkCase(string requestNo, MemberLetterCaseRequest request)
    {
        await service.LinkCaseAsync(requestNo, request.CaseNo!, UserCode);
        return Ok(new { message = "The case is linked." });
    }
}
