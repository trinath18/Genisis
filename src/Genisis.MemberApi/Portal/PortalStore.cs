using System.Data;
using Dapper;
using Genisis.MemberApi.Common;
using Genisis.MemberApi.Letters;

namespace Genisis.MemberApi.Portal;

/// <summary>A row of <c>Me_LetterCreate</c>.</summary>
public sealed record CreateOutcome
{
    /// <summary>0 when sent; the other values are explained at the procedure.</summary>
    public int Result { get; init; }
    /// <summary>Reference of the request.</summary>
    public string? Ref { get; init; }
}

/// <summary>What a member can read and send (the <c>memberportal.Me_*</c> procedures). Every call takes the signed-in member's number first.</summary>
public interface IPortalStore
{
    /// <summary>The policy and the people on it; null when the membership is gone.</summary>
    Task<(Policy Policy, IReadOnlyList<Person> People)?> OverviewAsync(string memberNo, DateOnly today);

    /// <summary>The benefit schedule.</summary>
    Task<IReadOnlyList<Benefit>> BenefitsAsync(string memberNo, DateOnly today);

    /// <summary>The hospitals the member can use.</summary>
    Task<IReadOnlyList<Hospital>> HospitalsAsync(string memberNo, DateOnly today);

    /// <summary>The claims, newest first.</summary>
    Task<IReadOnlyList<Claim>> ClaimsAsync(string memberNo);

    /// <summary>One claim, or null.</summary>
    Task<ClaimDetail?> ClaimAsync(string memberNo, string claimNo);

    /// <summary>The letters and requests, newest first.</summary>
    Task<IReadOnlyList<LetterRow>> LettersAsync(string memberNo, DateOnly today);

    /// <summary>One letter or request, or null.</summary>
    Task<LetterDetail?> LetterAsync(string memberNo, DateOnly today, string reference);

    /// <summary>Sends a request that has no <see cref="LetterRequest.Errors"/>.</summary>
    Task<CreateOutcome> CreateLetterAsync(string memberNo, DateOnly today, LetterRequest request);

    /// <summary>Attaches a document: 0 added, 1 no such request, 2 closed, 3 too many.</summary>
    Task<int> AddDocumentAsync(string memberNo, DateOnly today, string reference, string fileName, string contentType, byte[] content);

    /// <summary>Answers "information needed": 0 sent, 1 no such request, 2 nothing was asked.</summary>
    Task<int> ReplyAsync(string memberNo, string reference, string note);
}

/// <inheritdoc />
public sealed class PortalStore(MemberDb db) : IPortalStore
{
    private static DateTime Date(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);

    private async Task<IReadOnlyList<T>> ListAsync<T>(string procedure, object parameters)
    {
        await using var connection = db.Create();
        return (await connection.QueryAsync<T>(procedure, parameters, commandType: CommandType.StoredProcedure)).AsList();
    }

    /// <inheritdoc />
    public async Task<(Policy Policy, IReadOnlyList<Person> People)?> OverviewAsync(string memberNo, DateOnly today)
    {
        await using var connection = db.Create();
        await using var reader = await connection.QueryMultipleAsync("memberportal.Me_Overview", new { memberNo, today = Date(today) }, commandType: CommandType.StoredProcedure);
        var policy = await reader.ReadFirstOrDefaultAsync<Policy>();
        return policy is null ? null : (policy, (await reader.ReadAsync<Person>()).AsList());
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Benefit>> BenefitsAsync(string memberNo, DateOnly today) => ListAsync<Benefit>("memberportal.Me_Benefits", new { memberNo, today = Date(today) });

    /// <inheritdoc />
    public Task<IReadOnlyList<Hospital>> HospitalsAsync(string memberNo, DateOnly today) => ListAsync<Hospital>("memberportal.Me_Hospitals", new { memberNo, today = Date(today) });

    /// <inheritdoc />
    public Task<IReadOnlyList<Claim>> ClaimsAsync(string memberNo) => ListAsync<Claim>("memberportal.Me_Claims", new { memberNo });

    /// <inheritdoc />
    public async Task<ClaimDetail?> ClaimAsync(string memberNo, string claimNo)
    {
        var claim = (await ListAsync<Claim>("memberportal.Me_Claims", new { memberNo, caseNo = claimNo })).FirstOrDefault();
        return claim is null ? null : new ClaimDetail(claim, claim.Billed is null ? [] : await ListAsync<ClaimItem>("memberportal.Me_ClaimItems", new { memberNo, caseNo = claimNo }));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<LetterRow>> LettersAsync(string memberNo, DateOnly today) => ListAsync<LetterRow>("memberportal.Me_Letters", new { memberNo, today = Date(today) });

    /// <inheritdoc />
    public async Task<LetterDetail?> LetterAsync(string memberNo, DateOnly today, string reference)
    {
        await using var connection = db.Create();
        await using var reader = await connection.QueryMultipleAsync("memberportal.Me_Letter", new { memberNo, today = Date(today), @ref = reference }, commandType: CommandType.StoredProcedure);
        var letter = await reader.ReadFirstOrDefaultAsync<Letter>();
        return letter is null ? null : new LetterDetail(letter, (await reader.ReadAsync<LetterEvent>()).AsList(), (await reader.ReadAsync<LetterDocument>()).AsList());
    }

    /// <inheritdoc />
    public async Task<CreateOutcome> CreateLetterAsync(string memberNo, DateOnly today, LetterRequest request)
    {
        static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        await using var connection = db.Create();
        return await connection.QueryFirstAsync<CreateOutcome>("memberportal.Me_LetterCreate", new
        {
            memberNo, today = Date(today), coverId = request.CoverId, hospitalCode = request.HospitalCode, admissionType = request.AdmissionType,
            admissionDate = Date(request.AdmissionDate!.Value), nights = request.Nights, reason = Text(request.Reason), doctor = Text(request.Doctor),
            estimate = Math.Round(request.Estimate!.Value, 2), phone = Text(request.Phone),
        }, commandType: CommandType.StoredProcedure);
    }

    /// <inheritdoc />
    public async Task<int> AddDocumentAsync(string memberNo, DateOnly today, string reference, string fileName, string contentType, byte[] content)
    {
        await using var connection = db.Create();
        return await connection.ExecuteScalarAsync<int>("memberportal.Me_LetterDocumentAdd", new { memberNo, today = Date(today), @ref = reference, fileName, contentType, content }, commandType: CommandType.StoredProcedure);
    }

    /// <inheritdoc />
    public async Task<int> ReplyAsync(string memberNo, string reference, string note)
    {
        await using var connection = db.Create();
        return await connection.ExecuteScalarAsync<int>("memberportal.Me_LetterReply", new { memberNo, @ref = reference, note }, commandType: CommandType.StoredProcedure);
    }
}
