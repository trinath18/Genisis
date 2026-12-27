using Dapper;
using FluentValidation;
using Genisis.Api.Common;
using Genisis.Api.Data;

namespace Genisis.Api.MemberPortal;

/// <summary>A guarantee letter request a member sent from the member portal, in the staff's list.</summary>
public record MemberLetterRow
{
    /// <summary>Reference the member sees.</summary>
    public string RequestNo { get; set; } = "";

    /// <summary>S submitted, V under review (linked to a case), I waiting for the member, D declined.</summary>
    public string Status { get; set; } = "";

    /// <summary>Membership number.</summary>
    public string MemberNo { get; set; } = "";

    /// <summary>The patient's cover number (00 is the principal).</summary>
    public string CoverId { get; set; } = "";

    /// <summary>Patient's name.</summary>
    public string? Patient { get; set; }

    /// <summary>Hospital code.</summary>
    public string? HospitalCode { get; set; }

    /// <summary>Hospital name.</summary>
    public string? Hospital { get; set; }

    /// <summary>Planned, DaySurgery or Maternity.</summary>
    public string? AdmissionType { get; set; }

    /// <summary>Planned admission date.</summary>
    public DateTime AdmissionDate { get; set; }

    /// <summary>Expected nights.</summary>
    public int Nights { get; set; }

    /// <summary>The hospital's estimate, as the member gave it.</summary>
    public decimal Estimate { get; set; }

    /// <summary>The case linked to the request.</summary>
    public string? CaseNo { get; set; }

    /// <summary>The guarantee letter issued on that case.</summary>
    public string? LetterNo { get; set; }

    /// <summary>When it was sent.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Last change.</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>Number of documents attached.</summary>
    public int Documents { get; set; }
}

/// <summary>One request with what the list leaves out.</summary>
public record MemberLetterRequest : MemberLetterRow
{
    /// <summary>Reason for admission.</summary>
    public string? Reason { get; set; }

    /// <summary>Treating doctor.</summary>
    public string? Doctor { get; set; }

    /// <summary>The member's contact phone.</summary>
    public string? Phone { get; set; }

    /// <summary>The patient's limit left when the request was sent; null when the plan has none.</summary>
    public decimal? LimitLeft { get; set; }
}

/// <summary>Something that happened to a request.</summary>
public record MemberLetterEvent
{
    /// <summary>Status after it.</summary>
    public string Status { get; set; } = "";

    /// <summary>The message.</summary>
    public string? Note { get; set; }

    /// <summary>The staff user; null for the member.</summary>
    public string? ByUser { get; set; }

    /// <summary>When.</summary>
    public DateTime At { get; set; }
}

/// <summary>A document the member attached.</summary>
public record MemberLetterDocument
{
    /// <summary>Document number.</summary>
    public int DocumentId { get; set; }

    /// <summary>File name.</summary>
    public string FileName { get; set; } = "";

    /// <summary>PDF, JPEG or PNG; the portal checked the content.</summary>
    public string ContentType { get; set; } = "";

    /// <summary>Size.</summary>
    public int Bytes { get; set; }

    /// <summary>When it was sent.</summary>
    public DateTime UploadedAt { get; set; }
}

/// <summary>A request with its history and documents.</summary>
/// <param name="Request">The request.</param>
/// <param name="Events">Oldest first.</param>
/// <param name="Documents">Oldest first.</param>
public record MemberLetterDetail(MemberLetterRequest Request, IReadOnlyList<MemberLetterEvent> Events, IReadOnlyList<MemberLetterDocument> Documents);

/// <summary>A document's content.</summary>
public record MemberLetterFile
{
    /// <summary>File name.</summary>
    public string FileName { get; set; } = "";

    /// <summary>Content type.</summary>
    public string ContentType { get; set; } = "";

    /// <summary>The file.</summary>
    public byte[] Content { get; set; } = [];
}

/// <summary>A message the member will read.</summary>
public class MemberLetterNoteRequest
{
    /// <summary>What is needed, or why the request is declined.</summary>
    public string? Note { get; set; }
}

/// <summary>The case registered for a request.</summary>
public class MemberLetterCaseRequest
{
    /// <summary>Case number.</summary>
    public string? CaseNo { get; set; }
}

/// <summary>The member must be told something.</summary>
public sealed class MemberLetterNoteRequestValidator : RequestValidator<MemberLetterNoteRequest>
{
    /// <summary>Declares the rules.</summary>
    public MemberLetterNoteRequestValidator()
    {
        RuleFor(r => r.Note).Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Please Enter a Message for the Member");
        RuleFor(r => r.Note).MaximumLength(1000).WithMessage("The message is too long.");
    }
}

/// <summary>A case number is needed.</summary>
public sealed class MemberLetterCaseRequestValidator : RequestValidator<MemberLetterCaseRequest>
{
    /// <summary>Declares the rules.</summary>
    public MemberLetterCaseRequestValidator()
    {
        RuleFor(r => r.CaseNo).Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Please Enter Case No");
        RuleFor(r => r.CaseNo).MaximumLength(15).WithMessage("Case No is too long.");
    }
}

/// <summary>Reads and updates the requests (sql/member/050_staff.sql in the GenesisMember repository).</summary>
public interface IMemberLetterRepository
{
    /// <summary>The requests, by admission date.</summary>
    Task<List<MemberLetterRow>> ListAsync(IDbSession session, bool open, string? search);

    /// <summary>One request, or null.</summary>
    Task<MemberLetterDetail?> GetAsync(IDbSession session, string requestNo);

    /// <summary>One document, or null.</summary>
    Task<MemberLetterFile?> DocumentAsync(IDbSession session, string requestNo, int documentId);

    /// <summary>Sets I or D with a message: 0 done, 1 no such request, 2 decided already.</summary>
    Task<int> SetStatusAsync(IDbSession session, string requestNo, string status, string note, string userCode);

    /// <summary>Links a case: 0 done, 1 no such request, 2 decided already, 3 no such case, 4 another member's case, 5 the case has a request already.</summary>
    Task<int> LinkCaseAsync(IDbSession session, string requestNo, string caseNo, string userCode);
}

/// <inheritdoc />
public sealed class MemberLetterRepository : IMemberLetterRepository
{
    /// <inheritdoc />
    public Task<List<MemberLetterRow>> ListAsync(IDbSession session, bool open, string? search) =>
        session.Connection.ProcQueryAsync<MemberLetterRow>("genisis.MemberLetter_List", new { open, search }, session.Transaction);

    /// <inheritdoc />
    public async Task<MemberLetterDetail?> GetAsync(IDbSession session, string requestNo)
    {
        await using var reader = await session.Connection.ProcMultipleAsync("genisis.MemberLetter_Get", new { requestNo }, session.Transaction);
        var request = await reader.ReadFirstOrDefaultAsync<MemberLetterRequest>();
        return request is null ? null : new MemberLetterDetail(request, (await reader.ReadAsync<MemberLetterEvent>()).ToList(), (await reader.ReadAsync<MemberLetterDocument>()).ToList());
    }

    /// <inheritdoc />
    public Task<MemberLetterFile?> DocumentAsync(IDbSession session, string requestNo, int documentId) =>
        session.Connection.ProcFirstOrDefaultAsync<MemberLetterFile>("genisis.MemberLetter_Document", new { requestNo, documentId }, session.Transaction);

    /// <inheritdoc />
    public Task<int> SetStatusAsync(IDbSession session, string requestNo, string status, string note, string userCode) =>
        session.Connection.ProcScalarAsync<int>("genisis.MemberLetter_SetStatus", new { requestNo, status, note, user = userCode }, session.Transaction);

    /// <inheritdoc />
    public Task<int> LinkCaseAsync(IDbSession session, string requestNo, string caseNo, string userCode) =>
        session.Connection.ProcScalarAsync<int>("genisis.MemberLetter_LinkCase", new { requestNo, caseNo, user = userCode }, session.Transaction);
}

/// <summary>
/// The staff's side of the guarantee letter requests members send from the member portal. The staff register a case for a request as they do for a
/// hospital's call, link it here, and issue the letter on the case as always; the member then sees it as approved.
/// </summary>
public class MemberLetterService(IDbSessions sessions, IMemberLetterRepository repository, ILogger<MemberLetterService> log)
{
    private const string NoRequest = "Request not found.";
    private const string Decided = "This request is declined, or its guarantee letter has already been issued.";

    /// <summary>The requests that need work, or all of them; the search is an exact request, member or case number.</summary>
    public async Task<List<MemberLetterRow>> ListAsync(bool open, string? search)
    {
        await using var session = await sessions.OpenAsync();
        return await repository.ListAsync(session, open, string.IsNullOrWhiteSpace(search) ? null : search.Trim());
    }

    /// <summary>One request.</summary>
    public async Task<MemberLetterDetail> GetAsync(string requestNo)
    {
        await using var session = await sessions.OpenAsync();
        return await repository.GetAsync(session, requestNo) ?? throw new NotFoundException(NoRequest);
    }

    /// <summary>One document.</summary>
    public async Task<MemberLetterFile> DocumentAsync(string requestNo, int documentId)
    {
        await using var session = await sessions.OpenAsync();
        return await repository.DocumentAsync(session, requestNo, documentId) ?? throw new NotFoundException("Document not found.");
    }

    /// <summary>Asks the member for information.</summary>
    public Task AskAsync(string requestNo, string note, string userCode) => SetStatusAsync(requestNo, "I", note, userCode);

    /// <summary>Declines the request.</summary>
    public Task DeclineAsync(string requestNo, string note, string userCode) => SetStatusAsync(requestNo, "D", note, userCode);

    /// <summary>Links the case registered for the request.</summary>
    public async Task LinkCaseAsync(string requestNo, string caseNo, string userCode)
    {
        await using var session = await sessions.BeginAsync();
        switch (await repository.LinkCaseAsync(session, requestNo, caseNo.Trim(), userCode))
        {
            case 0: break;
            case 1: throw new NotFoundException(NoRequest);
            case 3: throw new BusinessRuleException("Case not found.");
            case 4: throw new BusinessRuleException("This case is for another member or patient.");
            case 5: throw new ConflictException("This case is already linked to another request.");
            default: throw new ConflictException(Decided);
        }

        await session.CommitAsync();
        log.LogInformation("Member letter request {Request} linked to case {Case} by {User}", requestNo, caseNo, userCode);
    }

    private async Task SetStatusAsync(string requestNo, string status, string note, string userCode)
    {
        await using var session = await sessions.BeginAsync();
        switch (await repository.SetStatusAsync(session, requestNo, status, note.Trim(), userCode))
        {
            case 0: break;
            case 1: throw new NotFoundException(NoRequest);
            default: throw new ConflictException(Decided);
        }

        await session.CommitAsync();
        log.LogInformation("Member letter request {Request} set to {Status} by {User}", requestNo, status, userCode);
    }
}

/// <summary>Registers the member portal's staff side.</summary>
public static class MemberPortalServiceCollectionExtensions
{
    /// <summary>Adds the repository and the service.</summary>
    public static IServiceCollection AddMemberPortalScreens(this IServiceCollection services)
    {
        services.AddSingleton<IMemberLetterRepository, MemberLetterRepository>();
        services.AddScoped<MemberLetterService>();
        return services;
    }
}
