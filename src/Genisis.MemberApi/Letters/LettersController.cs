using Genisis.MemberApi.Common;
using Genisis.MemberApi.Portal;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Genisis.MemberApi.Letters;

/// <summary>Guarantee letters. A member can ask for one; only the staff can issue it.</summary>
[Route("api/letters")]
public sealed class LettersController(IPortalStore store, BusinessClock clock, LetterPdf pdf, IOptions<PortalOptions> options, ILogger<LettersController> log) : MemberControllerBase
{
    private const string NotFoundMessage = "We can’t find that letter.";

    /// <summary>The letters and requests of the family, newest first.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<LetterRow>> List() => await store.LettersAsync(MemberNo, clock.Today);

    /// <summary>One letter or request.</summary>
    [HttpGet("{reference}")]
    public async Task<ActionResult<LetterDetail>> Get(string reference) => await FindAsync(reference) is { } found ? found : Missing(NotFoundMessage);

    /// <summary>The member's copy of an issued letter.</summary>
    [HttpGet("{reference}/pdf")]
    public async Task<IActionResult> Pdf(string reference)
    {
        if (await FindAsync(reference) is not { } found) return Missing(NotFoundMessage);
        if (found.Letter.Status != "Approved") return Problem("This letter hasn’t been issued yet.", statusCode: StatusCodes.Status409Conflict);
        if (await store.OverviewAsync(MemberNo, clock.Today) is not { } member) return Missing(NotFoundMessage);
        return File(pdf.Render(found, member.Policy), "application/pdf", $"{found.Letter.LetterNo}.pdf");
    }

    /// <summary>Sends a request.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimits.Write)]
    public async Task<ActionResult<LetterCreated>> Create(LetterRequest request)
    {
        var today = clock.Today;
        var errors = request.Errors(today);
        if (errors.Count > 0) return Invalid(errors);

        var outcome = await store.CreateLetterAsync(MemberNo, today, request);
        switch (outcome.Result)
        {
            case 0:
                log.LogInformation("Guarantee letter request {Ref} sent", outcome.Ref);
                return CreatedAtAction(nameof(Get), new { reference = outcome.Ref }, new LetterCreated(outcome.Ref!));
            case 1: return Invalid("coverId", "This person isn’t covered on the admission date.");
            case 2: return Invalid("hospitalCode", "This hospital isn’t in your network.");
            case 5: return Invalid("admissionDate", "Choose a date from today to 90 days ahead.");
            case 3: return Problem("You already have an open request for this person, hospital and date.", statusCode: StatusCodes.Status409Conflict);
            default: return Problem("You have too many open requests. Wait for a decision, or contact us.", statusCode: StatusCodes.Status409Conflict);
        }
    }

    /// <summary>Attaches a PDF, JPEG or PNG to an open request.</summary>
    [HttpPost("{reference}/documents")]
    [EnableRateLimiting(RateLimits.Write)]
    [RequestSizeLimit(26_000_000)]
    public async Task<IActionResult> AddDocument(string reference, IFormFile? file, CancellationToken cancellation)
    {
        var limit = Math.Clamp(options.Value.MaxDocumentMegabytes, 1, 25);
        if (file is null || file.Length == 0) return Invalid("file", "Choose a file.");
        if (file.Length > limit * 1024L * 1024L) return Invalid("file", $"The file is over {limit} MB.");
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellation);
        var content = buffer.ToArray();
        if (DocumentFile.ContentType(content) is not { } type) return Invalid("file", "Use a PDF, JPG or PNG file.");

        return await store.AddDocumentAsync(MemberNo, clock.Today, reference, DocumentFile.SafeName(file.FileName, type), type, content) switch
        {
            0 => NoContent(),
            2 => Problem("This request is closed, so documents can’t be added.", statusCode: StatusCodes.Status409Conflict),
            3 => Problem("This request already has the most documents it can have.", statusCode: StatusCodes.Status409Conflict),
            _ => Missing(NotFoundMessage),
        };
    }

    /// <summary>Answers "information needed" and sends the request back to the staff.</summary>
    [HttpPost("{reference}/reply")]
    [EnableRateLimiting(RateLimits.Write)]
    public async Task<IActionResult> Reply(string reference, LetterReply reply)
    {
        var note = reply.Note?.Trim() ?? "";
        if (note.Length is 0 or > 1000) return Invalid("note", note.Length == 0 ? "Write a short answer." : "Keep the answer under 1,000 characters.");
        return await store.ReplyAsync(MemberNo, reference, note) switch
        {
            0 => NoContent(),
            2 => Problem("We’re not waiting for anything on this request.", statusCode: StatusCodes.Status409Conflict),
            _ => Missing(NotFoundMessage),
        };
    }

    private async Task<LetterDetail?> FindAsync(string reference)
    {
        var found = reference.Length <= 40 ? await store.LetterAsync(MemberNo, clock.Today, reference) : null;
        return found is { Letter: { Status: "Approved", AdmissionDate: { } admission } } && options.Value.LetterValidDays is { } days
            ? found with { ValidUntil = DateOnly.FromDateTime(admission).AddDays(days) } : found;
    }

    private ActionResult Invalid(string field, string message) => Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private ActionResult Invalid(Dictionary<string, string[]> errors) => ValidationProblem(new ValidationProblemDetails(errors) { Status = StatusCodes.Status400BadRequest });
}
