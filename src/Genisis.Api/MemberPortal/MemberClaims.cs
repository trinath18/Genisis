using Dapper;
using Genisis.Api.Common;
using Genisis.Api.Data;

namespace Genisis.Api.MemberPortal;

/// <summary>A hospital claim a member sent for a bill they paid themselves, in the staff's list.</summary>
public record MemberClaimRow
{
    /// <summary>Reference the member sees.</summary>
    public string SubmissionNo { get; set; } = "";

    /// <summary>S submitted, V registered (linked to a case), I waiting for the member, D declined.</summary>
    public string Status { get; set; } = "";

    /// <summary>Membership number.</summary>
    public string MemberNo { get; set; } = "";

    /// <summary>The patient's cover number (00 is the principal).</summary>
    public string CoverId { get; set; } = "";

    /// <summary>Patient's name.</summary>
    public string? Patient { get; set; }

    /// <summary>Hospital code; null when the member typed the name.</summary>
    public string? PlaceCode { get; set; }

    /// <summary>Hospital name.</summary>
    public string? PlaceName { get; set; }

    /// <summary>Inpatient, Outpatient, DaySurgery and so on, as the portal stores it.</summary>
    public string? VisitType { get; set; }

    /// <summary>Visit or admission date.</summary>
    public DateTime VisitDate { get; set; }

    /// <summary>Bill or receipt number.</summary>
    public string? ReceiptNo { get; set; }

    /// <summary>What the member paid.</summary>
    public decimal Amount { get; set; }

    /// <summary>The case linked to the claim.</summary>
    public string? CaseNo { get; set; }

    /// <summary>When it was sent.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Last change.</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>Number of documents attached.</summary>
    public int Documents { get; set; }
}

/// <summary>One claim with what the list leaves out.</summary>
public record MemberClaimSubmission : MemberClaimRow
{
    /// <summary>Discharge date of a stay.</summary>
    public DateTime? DischargeDate { get; set; }

    /// <summary>What the visit was for.</summary>
    public string? Reason { get; set; }

    /// <summary>The member's bank.</summary>
    public string? BankName { get; set; }

    /// <summary>Name on the account.</summary>
    public string? AccountName { get; set; }

    /// <summary>The whole account number, to pay the member.</summary>
    public string? AccountNo { get; set; }

    /// <summary>The member's contact phone.</summary>
    public string? Phone { get; set; }
}

/// <summary>A claim with its history and documents.</summary>
/// <param name="Claim">The claim.</param>
/// <param name="Events">Oldest first.</param>
/// <param name="Documents">Oldest first.</param>
public record MemberClaimDetail(MemberClaimSubmission Claim, IReadOnlyList<MemberRequestEvent> Events, IReadOnlyList<MemberRequestDocument> Documents);

/// <summary>Reads and updates the hospital claims (sql/member/070_claims.sql in the GenesisMember repository). Clinic claims belong to CIS and are never found here.</summary>
public interface IMemberClaimRepository
{
    /// <summary>The claims, the oldest first.</summary>
    Task<List<MemberClaimRow>> ListAsync(IDbSession session, bool open, string? search);

    /// <summary>One claim, or null.</summary>
    Task<MemberClaimDetail?> GetAsync(IDbSession session, string submissionNo);

    /// <summary>One document, or null.</summary>
    Task<MemberRequestFile?> DocumentAsync(IDbSession session, string submissionNo, int documentId);

    /// <summary>Sets I or D with a message: 0 done, 1 no such claim, 2 declined already, 3 registered, so it cannot be declined here.</summary>
    Task<int> SetStatusAsync(IDbSession session, string submissionNo, string status, string note, string userCode);

    /// <summary>Links a case: 0 done, 1 no such claim, 2 declined already, 3 no such case, 4 another member's case, 5 the case has a claim already.</summary>
    Task<int> LinkCaseAsync(IDbSession session, string submissionNo, string caseNo, string userCode);
}

/// <inheritdoc />
public sealed class MemberClaimRepository : IMemberClaimRepository
{
    private const string Hospital = "H";

    /// <inheritdoc />
    public Task<List<MemberClaimRow>> ListAsync(IDbSession session, bool open, string? search) =>
        session.Connection.ProcQueryAsync<MemberClaimRow>("genisis.MemberClaim_List", new { cover = Hospital, open, search }, session.Transaction);

    /// <inheritdoc />
    public async Task<MemberClaimDetail?> GetAsync(IDbSession session, string submissionNo)
    {
        await using var reader = await session.Connection.ProcMultipleAsync("genisis.MemberClaim_Get", new { cover = Hospital, submissionNo }, session.Transaction);
        var claim = await reader.ReadFirstOrDefaultAsync<MemberClaimSubmission>();
        if (claim is null) return null;
        var events = (await reader.ReadAsync<MemberRequestEvent>()).ToList();
        var documents = (await reader.ReadAsync<MemberRequestDocument>()).ToList();
        claim.Documents = documents.Count;
        return new MemberClaimDetail(claim, events, documents);
    }

    /// <inheritdoc />
    public Task<MemberRequestFile?> DocumentAsync(IDbSession session, string submissionNo, int documentId) =>
        session.Connection.ProcFirstOrDefaultAsync<MemberRequestFile>("genisis.MemberClaim_Document", new { cover = Hospital, submissionNo, documentId }, session.Transaction);

    /// <inheritdoc />
    public Task<int> SetStatusAsync(IDbSession session, string submissionNo, string status, string note, string userCode) =>
        session.Connection.ProcScalarAsync<int>("genisis.MemberClaim_SetStatus", new { cover = Hospital, submissionNo, status, note, user = userCode }, session.Transaction);

    /// <inheritdoc />
    public Task<int> LinkCaseAsync(IDbSession session, string submissionNo, string caseNo, string userCode) =>
        session.Connection.ProcScalarAsync<int>("genisis.MemberClaim_LinkCase", new { cover = Hospital, submissionNo, caseNo, user = userCode }, session.Transaction);
}

/// <summary>
/// The staff's side of the claims members send for hospital bills they paid (pay and claim). The staff register a reimbursement case as they do for a paper claim
/// and link it here; it is assessed and paid as always, and the member follows that case.
/// </summary>
public class MemberClaimService(IDbSessions sessions, IMemberClaimRepository repository, ILogger<MemberClaimService> log)
{
    private const string NoClaim = "Claim not found.";
    private const string Declined = "This claim is declined already.";

    /// <summary>The claims that need work, or all of them; the search is an exact claim, member or case number.</summary>
    public async Task<List<MemberClaimRow>> ListAsync(bool open, string? search)
    {
        await using var session = await sessions.OpenAsync();
        return await repository.ListAsync(session, open, string.IsNullOrWhiteSpace(search) ? null : search.Trim());
    }

    /// <summary>One claim.</summary>
    public async Task<MemberClaimDetail> GetAsync(string submissionNo)
    {
        await using var session = await sessions.OpenAsync();
        return await repository.GetAsync(session, submissionNo) ?? throw new NotFoundException(NoClaim);
    }

    /// <summary>One document.</summary>
    public async Task<MemberRequestFile> DocumentAsync(string submissionNo, int documentId)
    {
        await using var session = await sessions.OpenAsync();
        return await repository.DocumentAsync(session, submissionNo, documentId) ?? throw new NotFoundException("Document not found.");
    }

    /// <summary>Asks the member for information.</summary>
    public Task AskAsync(string submissionNo, string note, string userCode) => SetStatusAsync(submissionNo, "I", note, userCode);

    /// <summary>Declines the claim.</summary>
    public Task DeclineAsync(string submissionNo, string note, string userCode) => SetStatusAsync(submissionNo, "D", note, userCode);

    /// <summary>Links the case registered for the claim.</summary>
    public async Task LinkCaseAsync(string submissionNo, string caseNo, string userCode)
    {
        await using var session = await sessions.BeginAsync();
        switch (await repository.LinkCaseAsync(session, submissionNo, caseNo.Trim(), userCode))
        {
            case 0: break;
            case 1: throw new NotFoundException(NoClaim);
            case 3: throw new BusinessRuleException("Case not found.");
            case 4: throw new BusinessRuleException("This case is for another member or patient.");
            case 5: throw new ConflictException("This case is already linked to another claim.");
            default: throw new ConflictException(Declined);
        }

        await session.CommitAsync();
        log.LogInformation("Member claim {Claim} linked to case {Case} by {User}", submissionNo, caseNo, userCode);
    }

    private async Task SetStatusAsync(string submissionNo, string status, string note, string userCode)
    {
        await using var session = await sessions.BeginAsync();
        switch (await repository.SetStatusAsync(session, submissionNo, status, note.Trim(), userCode))
        {
            case 0: break;
            case 1: throw new NotFoundException(NoClaim);
            case 3: throw new ConflictException("This claim is registered as a case. Reject it on the case.");
            default: throw new ConflictException(Declined);
        }

        await session.CommitAsync();
        log.LogInformation("Member claim {Claim} set to {Status} by {User}", submissionNo, status, userCode);
    }
}
