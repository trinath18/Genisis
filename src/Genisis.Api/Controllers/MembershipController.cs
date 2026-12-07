using System.Data;
using Dapper;
using Genisis.Api.Auth;
using Genisis.Api.Common.Errors;
using Genisis.Api.Data;
using Genisis.Api.Membership;
using Microsoft.AspNetCore.Mvc;
using static Genisis.Api.Data.RowMapper;

namespace Genisis.Api.Controllers;

/// <summary>Read-only port of VB6 frmNewMBMEnquiry / frmSearchMBM05 (Membership > Enquiry).</summary>
[ApiController]
[Route("api/membership")]
[RequireAccess(AccessRight.MembershipEnquiry)]
public class MembershipController(DbConnections db, IEnquiryTabsService tabs) : ControllerBase
{
    private const int MaxSearchRows = 200;

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string q, [FromQuery] string by = "number")
    {
        q = (q ?? "").Trim();
        if (q.Length < 3) return BadRequest(new { message = "Enter at least 3 characters." });

        by = by.ToLowerInvariant();
        if (by is not ("number" or "name" or "ic" or "policy"))
            return BadRequest(new { message = "by must be one of: number, name, ic, policy." });

        await using var conn = db.MainDb();
        var rows = await conn.ProcQueryAsync<dynamic>("genisis.Membership_Search",
            new { max = MaxSearchRows, by, q, prefix = SqlText.EscapeLike(q) + "%" });
        return Ok(ToDictionaries(rows));
    }

    /// <summary>The desktop's Pre and Next: the membership number just before or after <paramref name="from"/> (dbo.MBM order). 404 at either end, with the desktop's message.</summary>
    [HttpGet("adjacent")]
    public async Task<IActionResult> Adjacent([FromQuery] string? from, [FromQuery] string direction = "next")
    {
        from = (from ?? "").Trim();
        if (from.Length == 0) return BadRequest(new { message = "Please Enter Membership No" });
        direction = direction.ToLowerInvariant();
        if (direction is not ("next" or "previous"))
            return BadRequest(new { message = "direction must be next or previous." });

        await using var conn = db.MainDb();
        var number = await conn.ProcScalarAsync<string>("genisis.Membership_Adjacent", new { mbmNumber = from, next = direction == "next" });
        if (number is null)
            return NotFound(new { message = direction == "next" ? "Last Record Reached!" : "First Record Reached!" });
        return Ok(new { mbmNumber = number.Trim() });
    }

    [HttpGet("{mbmNumber}")]
    public async Task<IActionResult> Get(string mbmNumber)
    {
        mbmNumber = mbmNumber.Trim();
        await using var conn = db.MainDb();
        var rows = ToDictionaries(await conn.QueryAsync(
            "SearchMBMCovPersonsProc", new { MBMNumber = mbmNumber }, commandType: CommandType.StoredProcedure));
        if (rows.Count == 0) return NotFound(new { message = "Membership not found." });

        var principal = rows[0];
        var covered = rows
            .Where(r => r.TryGetValue("MBMCCoverID", out var id) && id is string s && s.Length > 0)
            .GroupBy(r => (string)r["MBMCCoverID"]!)
            .Select(g => g.First())
            .ToList();

        using var grid = await conn.ProcMultipleAsync("genisis.Membership_Details", new
        {
            mbmNumber,
            plnCode = Str(principal, "PLNCode"),
            insCode = Str(principal, "INSCode"),
            hltCode = Str(principal, "HLTCode"),
            effDate = principal.GetValueOrDefault("MBMPayorEffDate") as DateTime? ?? DateTime.Today,
            expDate = principal.GetValueOrDefault("MBMPayorExpDate") as DateTime?,
        });
        var plan = await grid.ReadFirstOrDefaultAsync();
        var annualLimit = await grid.ReadFirstOrDefaultAsync();
        var clinic = await grid.ReadAsync();
        var benefitLimits = await grid.ReadAsync();
        // Absent where the database still has the older procedure.
        var casePolicyYear = grid.IsConsumed ? null : await grid.ReadFirstOrDefaultAsync();

        return Ok(new
        {
            principal,
            coveredPersons = covered,
            plan = plan is null ? null : ToDictionary(plan),
            annualLimit = annualLimit is null ? null : ToDictionary(annualLimit),
            clinic = ToDictionaries(clinic),
            benefitLimits = ToDictionaries(benefitLimits),
            casePolicyYear = casePolicyYear is null ? null : ToDictionary(casePolicyYear),
        });
    }

    [HttpGet("{mbmNumber}/adjustments")]
    public async Task<IActionResult> Adjustments(string mbmNumber)
    {
        await using var conn = db.MainDb();
        var rows = await conn.ProcQueryAsync<dynamic>("genisis.Membership_Adjustments", new { mbmNumber = mbmNumber.Trim() });
        return Ok(ToDictionaries(rows));
    }

    [HttpGet("{mbmNumber}/cases")]
    public async Task<IActionResult> Cases(string mbmNumber)
    {
        await using var conn = db.MainDb();
        var rows = await conn.QueryAsync(
            "SearchCas", new { MBMNumber = mbmNumber.Trim() }, commandType: CommandType.StoredProcedure);
        return Ok(ToDictionaries(rows));
    }

    [HttpGet("{mbmNumber}/case-history")]
    public async Task<IActionResult> CaseHistory(string mbmNumber)
    {
        await using var conn = db.MainDb();
        var ic = await GetIc(conn, mbmNumber);
        if (ic is null) return NotFound(new { message = "Membership not found." });
        var rows = await conn.QueryAsync(
            "SearchCasHistory", new { ICNumber = ic }, commandType: CommandType.StoredProcedure);
        return Ok(ToDictionaries(rows));
    }

    [HttpGet("{mbmNumber}/member-history")]
    public async Task<IActionResult> MemberHistory(string mbmNumber)
    {
        await using var conn = db.MainDb();
        var ic = await GetIc(conn, mbmNumber);
        if (ic is null) return NotFound(new { message = "Membership not found." });
        using var grid = await conn.ProcMultipleAsync("genisis.Membership_History", new { ic });
        var principal = await grid.ReadAsync();
        var supplementary = await grid.ReadAsync();

        return Ok(new { principal = ToDictionaries(principal), supplementary = ToDictionaries(supplementary) });
    }

    [HttpGet("{mbmNumber}/account")]
    public async Task<IActionResult> Account(string mbmNumber)
    {
        await using var conn = db.MainDb();
        var rows = await conn.ProcQueryAsync<dynamic>("genisis.Membership_Account", new { mbmNumber = mbmNumber.Trim() });
        return Ok(ToDictionaries(rows));
    }

    [HttpGet("{mbmNumber}/notes")]
    public async Task<IActionResult> Notes(string mbmNumber)
    {
        await using var conn = db.MainDb();
        var ic = await GetIc(conn, mbmNumber);
        if (ic is null) return NotFound(new { message = "Membership not found." });
        using var grid = await conn.ProcMultipleAsync("genisis.Membership_Notes", new { ic });
        var exclusions = await grid.ReadAsync();
        var remarks = await grid.ReadAsync();
        return Ok(new { exclusions = ToDictionaries(exclusions), remarks = ToDictionaries(remarks) });
    }

    private ObjectResult MembershipNotFound() =>
        new(Problems.Create(HttpContext, StatusCodes.Status404NotFound, "Not found", "Membership not found.")) { StatusCode = StatusCodes.Status404NotFound };

    /// <summary>HIS Benefits tab: the principal's schedule, plus the supplementaries' schedule when they are on another plan.</summary>
    [HttpGet("{mbmNumber}/benefits")]
    public async Task<ActionResult<BenefitSchedules>> GetBenefits(string mbmNumber, CancellationToken cancellationToken) =>
        await tabs.GetBenefitsAsync(mbmNumber, cancellationToken) is { } result ? Ok(result) : MembershipNotFound();

    [HttpGet("{mbmNumber}/account-history")]
    public async Task<IActionResult> GetAccountHistory(string mbmNumber, CancellationToken cancellationToken) =>
        await tabs.GetAccountHistoryAsync(mbmNumber, cancellationToken) is { } rows ? Ok(rows) : MembershipNotFound();

    [HttpGet("{mbmNumber}/fees")]
    public async Task<IActionResult> GetFees(string mbmNumber, CancellationToken cancellationToken) =>
        await tabs.GetFeesAsync(mbmNumber, cancellationToken) is { } row ? Ok(row) : MembershipNotFound();

    [HttpGet("{mbmNumber}/non-disclosure")]
    public async Task<IActionResult> GetNonDisclosure(string mbmNumber, CancellationToken cancellationToken) =>
        await tabs.GetNonDisclosureAsync(mbmNumber, cancellationToken) is { } rows ? Ok(rows) : MembershipNotFound();

    [HttpGet("{mbmNumber}/policy-terms")]
    public async Task<IActionResult> GetPolicyTerms(string mbmNumber, CancellationToken cancellationToken)
    {
        var (found, terms) = await tabs.GetPolicyTermsAsync(mbmNumber, cancellationToken);
        return found ? Ok(terms) : MembershipNotFound();
    }

    [HttpGet("{mbmNumber}/lifetime-limits")]
    public async Task<IActionResult> GetLifetimeLimits(string mbmNumber, CancellationToken cancellationToken) =>
        Ok(await tabs.GetLifetimeLimitsAsync(mbmNumber, cancellationToken));

    [HttpGet("{mbmNumber}/takeover-claims")]
    public async Task<IActionResult> GetTakeoverClaims(string mbmNumber, CancellationToken cancellationToken) =>
        await tabs.GetTakeoverClaimsAsync(mbmNumber, cancellationToken) is { } rows ? Ok(rows) : MembershipNotFound();

    [HttpGet("{mbmNumber}/worksheets")]
    public async Task<IActionResult> GetWorksheets(string mbmNumber, CancellationToken cancellationToken) =>
        Ok(await tabs.GetWorksheetsAsync(mbmNumber, cancellationToken));

    /// <summary>Policy Wording tab: image / PDF files in Documents:PolicyWordingPath\&lt;plan's policy wording&gt; (desktop addTheFiles).</summary>
    [HttpGet("{mbmNumber}/policy-wording")]
    public async Task<ActionResult<PolicyWordingList>> GetPolicyWording(string mbmNumber, CancellationToken cancellationToken) =>
        Ok(await tabs.GetPolicyWordingAsync(mbmNumber, cancellationToken));

    [HttpGet("{mbmNumber}/policy-wording/{file}")]
    public async Task<IActionResult> GetPolicyWordingFile(string mbmNumber, string file, CancellationToken cancellationToken)
    {
        var found = await tabs.FindPolicyWordingFileAsync(mbmNumber, file, cancellationToken);
        return found is null ? NotFound() : PhysicalFile(found.Path, found.ContentType, found.FileName);
    }

    private static Task<string?> GetIc(Microsoft.Data.SqlClient.SqlConnection conn, string mbmNumber) =>
        conn.ProcScalarAsync<string?>("genisis.Membership_GetIc", new { mbmNumber = mbmNumber.Trim() });

    private static string? Str(Dictionary<string, object?> row, string key) =>
        row.TryGetValue(key, out var v) ? v?.ToString() : null;

}