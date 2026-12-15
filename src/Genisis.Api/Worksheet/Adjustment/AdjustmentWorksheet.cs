using Dapper;
using FluentValidation;
using Genisis.Api.Common;
using Genisis.Api.Data;
using Genisis.Api.Worksheet.Calculation;
using Genisis.Api.Worksheet.Engine;
using Genisis.Api.Worksheet.Enquiry;

namespace Genisis.Api.Worksheet.Adjustment;

/// <summary>What Adjustment's Save checks and the figures saved with the version (<c>genisis.WorksheetAdjustment_State</c>).</summary>
public sealed record AdjustmentState
{
    /// <summary>The version is the case's last: no version after it.</summary>
    public bool LastVersion { get; set; }

    /// <summary>The version has been sent to the bordereaux (<c>ClaimBordxStatus</c>).</summary>
    public bool Bordxed { get; set; }

    /// <summary>The case's claimability.</summary>
    public string? Claimability { get; set; }

    /// <summary>The patient's plan code.</summary>
    public string? PlanCode { get; set; }

    /// <summary>The payor's code.</summary>
    public string? PayorCode { get; set; }

    /// <summary>The pay-to of the version's last invoice: <c>H</c> hospital, <c>M</c> member.</summary>
    public string? PayTo { get; set; }

    /// <summary>The invoices of the version.</summary>
    public int InvoiceCount { get; set; }

    /// <summary>The final diagnoses of the case.</summary>
    public int FinalDiagnosisCount { get; set; }

    /// <summary>The co-payment saved.</summary>
    public decimal CoPayment { get; set; }

    /// <summary>The limit exceeded saved.</summary>
    public decimal LimitExceeded { get; set; }

    /// <summary>The total approved saved.</summary>
    public decimal TotalApproved { get; set; }

    /// <summary>The final approve saved: what the member's available limit was charged with.</summary>
    public decimal FinalApprove { get; set; }

    /// <summary>The member's available limit before the worksheet, as saved.</summary>
    public decimal PreviousBalance { get; set; }
}

/// <summary>The Worksheet tab of Worksheet Adjustment: the saved grid of one version, or the grid worked out again with the limits the user typed.</summary>
public sealed class AdjustmentWorksheet
{
    /// <summary>The 29 rows.</summary>
    public List<CalculationLine> Lines { get; set; } = [];

    /// <summary>The column totals.</summary>
    public WorksheetTotals Totals { get; set; } = new(0m, 0m, 0m, 0m);

    /// <summary>The summary rows: saved, or worked out again when limits were typed.</summary>
    public CalculationSummary Summary { get; set; } = new(0m, 0m, 0m, 0m, null);

    /// <summary>Limits were typed: the figures are worked out again and differ from what is saved until Save is pressed.</summary>
    public bool Changed { get; set; }

    /// <summary>Limits can be typed: the case's claimability allows it.</summary>
    public bool LimitsEditable { get; set; }

    /// <summary>Why Save cannot write this version (not the last version, bordxed, the claimability), or <c>null</c>.</summary>
    public string? Blocked { get; set; }
}

/// <summary>Adjustment's Save: the limits typed and whether the user answered yes to "Are you sure?".</summary>
public sealed record AdjustmentWorksheetRequest
{
    /// <summary>The limits typed into the grid.</summary>
    public List<LimitEdit> Limits { get; set; } = [];

    /// <summary>The user answered yes to "Are you sure?".</summary>
    public bool Confirmed { get; set; }
}

/// <summary>What Adjustment's Save did.</summary>
/// <param name="Saved">The version was written.</param>
/// <param name="Confirm">The question to ask (answering yes sends the request again confirmed); <c>null</c> when none. Nothing was written.</param>
/// <param name="MemberBalance">What was done to the member's available limit; <c>null</c> when what the worksheet approves did not change.</param>
/// <param name="Notes">What the user should know (what the save did not do).</param>
public record AdjustmentWorksheetResult(bool Saved, string? Confirm, MemberBalanceResult? MemberBalance, List<string> Notes);

/// <summary>Checks Adjustment's Save request.</summary>
public sealed class AdjustmentWorksheetRequestValidator : AbstractValidator<AdjustmentWorksheetRequest>
{
    /// <summary>Sets up the rules.</summary>
    public AdjustmentWorksheetRequestValidator()
    {
        RuleFor((r) => r.Limits).NotNull().Must((l) => l.Count <= 29).WithMessage("At most 29 limits can be sent.");
        RuleForEach((r) => r.Limits).SetValidator(new LimitEditValidator());
    }
}

/// <summary>The rules of Adjustment's Worksheet tab and Save (<c>FGrid_Click</c> and <c>cmdApprove_Click</c> of <c>frmWorksheetAdj2013</c>) that need no database.</summary>
public static class AdjustmentWorksheetRules
{
    /// <summary>The desktop's message for a version that has a later one.</summary>
    public const string NotLastVersion = "This worksheet cannot be amended";

    /// <summary>A bordxed version: the desktop disables Save.</summary>
    public const string Bordxed = "This worksheet has been sent to the bordereaux, so it cannot be changed.";

    /// <summary>The desktop's message for a version without invoices.</summary>
    public const string NoInvoice = "Worksheet cannot be saved without any invoice!";

    /// <summary>The desktop's message for a case without a final diagnosis.</summary>
    public const string NoFinalDiagnosis = "Final Diagnosis cannot be saved without any invoice!";

    /// <summary>Save pressed without a limit typed.</summary>
    public const string NothingTyped = "Type a limit into the worksheet before saving it.";

    /// <summary>What the save does not do, for the user.</summary>
    public const string NoteExcessLetter = "The excess letter was not written again: use the Excess Letter button if the excess changed.";

    /// <summary>Why Save cannot write the version (before limits are looked at), or <c>null</c>.</summary>
    public static string? Blocked(AdjustmentState state) =>
        !state.LastVersion ? NotLastVersion : state.Bordxed ? Bordxed : !LimitEditRules.Editable(state.Claimability) ? LimitEditRules.CheckClaimability : null;

    /// <summary>The checks of Save in the desktop's order; the first problem, or <c>null</c>.</summary>
    public static string? Problem(AdjustmentState state, IReadOnlyCollection<LimitEdit> edits) =>
        edits.All((e) => LimitEditRules.Text(e.Text) is null) ? NothingTyped
        : Blocked(state) ?? (state.InvoiceCount == 0 ? NoInvoice : state.FinalDiagnosisCount == 0 ? NoFinalDiagnosis : null);

    /// <summary>The saved grid of the version: every row as saved in <c>ClaimLimit</c>, <c>ClaimActual</c>, <c>ClaimApprove</c>, <c>ClaimHos</c> and <c>ClaimMember</c>.</summary>
    public static WorksheetEvaluation SavedGrid(IEnumerable<EnquiryBenefit> rows)
    {
        var lines = rows.OrderBy((r) => r.Slot)
            .Select((r) => new WorksheetLine(r.Slot, r.Actual ?? 0m, r.LimitText, r.Approved ?? 0m, r.Hospital ?? 0m, r.Member ?? 0m)).ToList();
        return new WorksheetEvaluation(lines, new WorksheetTotals(lines.Sum((l) => l.Actual), lines.Sum((l) => l.Approved), lines.Sum((l) => l.ToHospital), lines.Sum((l) => l.ToMember)));
    }

    /// <summary>
    /// The grid and the summary rows of the tab. Without a limit typed they are as saved; with one, the rows typed into are worked out again (<see cref="LimitEditRules.Apply(WorksheetEvaluation, IEnumerable{LimitEdit})"/>),
    /// the other rows keep their saved figures, and the co-payment and the summary rows follow (<c>getFinalTotal</c>), held to the member's available limit saved with the version.
    /// </summary>
    public static (WorksheetEvaluation Grid, WorksheetFinal Final, bool Changed) Work(WorksheetEvaluation saved, AdjustmentState state, PlanTerms? terms, IReadOnlyCollection<LimitEdit>? edits)
    {
        var grid = LimitEditRules.Apply(saved, edits);
        decimal Excess(WorksheetEvaluation g) => g.Lines.Where((l) => l.ToMember < 0).Sum((l) => l.ToMember);
        decimal Payable(WorksheetEvaluation g) => g.Lines.Where((l) => l.ToMember > 0).Sum((l) => l.ToMember);
        if (ReferenceEquals(grid, saved))
            return (saved, new WorksheetFinal(saved.Totals.Approved, state.CoPayment, state.LimitExceeded, state.TotalApproved, state.FinalApprove, Excess(saved), Payable(saved)), false);
        return (grid, WorksheetRules.Final(grid, CoPaymentRules.CoPayment(grid, terms), state.PreviousBalance), true);
    }

    /// <summary>The last benefit row of the grid; the rows after it (Others - No Co-Pay excepted) have no plan entitlement.</summary>
    public const int LastEntitlementSlot = 26;

    /// <summary>
    /// The "Days/Mths@Limit(MAX)" cell of a row (<c>display_benefit</c>): the plan's entitlement of its benefit code, a dash when the plan has none or the claimability locks the grid. Room &amp; Board's cell stays
    /// empty instead of dashed (the desktop's loop dashes rows 2 to 26); the service-tax rows have none.
    /// </summary>
    public static string? Entitlement(int slot, string? code, IReadOnlyDictionary<string, string> plan, string? claimability)
    {
        if (slot > LastEntitlementSlot) return null;
        var none = slot == PlanLimitRules.RoomAndBoard ? "" : "-";
        if (!LimitEditRules.Editable(claimability) || string.IsNullOrWhiteSpace(code)) return none;
        return plan.TryGetValue(code.Trim(), out var text) ? text : none;
    }

    /// <summary>The rows of the grid, with the captions the Enquiry gives them and the plan's entitlement of each.</summary>
    public static List<CalculationLine> Lines(WorksheetEvaluation grid, IEnumerable<EnquiryBenefit> rows, IReadOnlyDictionary<string, string> plan, string? claimability)
    {
        var captions = rows.ToDictionary((r) => r.Slot);
        return grid.Lines.Select((l) =>
        {
            captions.TryGetValue(l.Slot, out var c);
            return new CalculationLine
            {
                Slot = l.Slot, Category = c?.Category, Benefit = c?.Benefit ?? $"Row {l.Slot}", Limit = l.Limit, SavedLimit = c?.LimitText,
                PlanEntitlement = Entitlement(l.Slot, c?.BenefitCode, plan, claimability),
                Actual = l.Actual, Approved = l.Approved, ToHospital = l.ToHospital, ToMember = l.ToMember,
            };
        }).ToList();
    }

    /// <summary>The cells of one grid table for the rows typed into, by the column the plan layout writes them to; a row the layout has no column for is not written (as the desktop's <c>saveLimit</c>).</summary>
    public static Dictionary<string, string> Cells(WorksheetEvaluation grid, bool flat, IReadOnlySet<int> slots, char table) =>
        WorksheetRows.Columns(flat).Where((c) => slots.Contains(c.Slot)).ToDictionary((c) => c.Column, (c) =>
        {
            var line = grid.Lines.First((l) => l.Slot == c.Slot);
            return table switch
            {
                'L' => string.IsNullOrWhiteSpace(line.Limit) ? WorksheetRows.Dash : line.Limit.Trim(),
                'A' => WorksheetRows.Cell(line.Approved, WorksheetRows.Kind.Approved, c.Slot),
                _ => WorksheetRows.Cell(line.ToMember, WorksheetRows.Kind.Member, c.Slot),
            };
        });
}

/// <summary>Reads and writes what Adjustment's Worksheet tab and Save need.</summary>
public interface IAdjustmentWorksheetRepository
{
    /// <summary>The checks and saved figures of a version; <c>null</c> when it does not exist.</summary>
    Task<AdjustmentState?> StateAsync(IDbSession session, string caseNo, int version);

    /// <summary>Writes the given columns of one grid table (<c>L</c> limits, <c>A</c> approved, <c>M</c> member) of a version; the others keep what they hold.</summary>
    Task WriteGridAsync(IDbSession session, string caseNo, int version, char table, IReadOnlyDictionary<string, string> cells);

    /// <summary>Writes the Y/N row of <c>ClaimPayMBMStatus</c>.</summary>
    Task WritePayMbmStatusAsync(IDbSession session, string caseNo, int version, IReadOnlyDictionary<string, string> flags);

    /// <summary>Writes the totals of the version row of <c>Claim</c>.</summary>
    Task WriteTotalsAsync(IDbSession session, string caseNo, int version, IReadOnlyDictionary<string, decimal> totals);

    /// <summary>Takes an amount off the member's available limit (a negative amount gives it back); with <c>apply</c> false only says what would be done.</summary>
    Task<MemberBalanceResult?> MemberBalanceAsync(IDbSession session, string caseNo, int version, decimal amount, bool apply);
}

/// <inheritdoc />
public sealed class AdjustmentWorksheetRepository : IAdjustmentWorksheetRepository
{
    /// <inheritdoc />
    public Task<AdjustmentState?> StateAsync(IDbSession session, string caseNo, int version) =>
        session.Connection.ProcFirstOrDefaultAsync<AdjustmentState>("genisis.WorksheetAdjustment_State", new { cas = caseNo, version }, session.Transaction);

    /// <inheritdoc />
    public async Task WriteGridAsync(IDbSession session, string caseNo, int version, char table, IReadOnlyDictionary<string, string> cells)
    {
        if (cells.Count == 0) return;
        var p = new DynamicParameters();
        p.Add("cas", caseNo);
        p.Add("version", version);
        p.Add("table", table.ToString());
        foreach (var (column, text) in cells) p.Add(column, text);
        await session.Connection.ProcScalarAsync<int>("genisis.WorksheetAdjustment_SaveGrid", p, session.Transaction);
    }

    /// <inheritdoc />
    public async Task WritePayMbmStatusAsync(IDbSession session, string caseNo, int version, IReadOnlyDictionary<string, string> flags)
    {
        var p = new DynamicParameters();
        p.Add("cas", caseNo);
        p.Add("version", version);
        foreach (var column in PayMbmStatusRow.AllColumns) p.Add(column, flags.GetValueOrDefault(column));
        await session.Connection.ProcScalarAsync<int>("genisis.WorksheetSave_PayMbmStatus", p, session.Transaction);
    }

    /// <inheritdoc />
    public async Task WriteTotalsAsync(IDbSession session, string caseNo, int version, IReadOnlyDictionary<string, decimal> totals)
    {
        var p = new DynamicParameters();
        p.Add("cas", caseNo);
        p.Add("version", version);
        foreach (var column in new[] { "CLMTotalActual", "CLMTotalApproved", "CLMFinalApprove", "CLMCoPayRB", "CLMLimitExceeded", "CLMExcess", "CLMReimburse", "CLMPayableByMedix2H", "CLMPayableByMedix2M" })
            p.Add(column, totals.GetValueOrDefault(column));
        await session.Connection.ProcScalarAsync<int>("genisis.WorksheetAdjustment_SaveTotals", p, session.Transaction);
    }

    /// <inheritdoc />
    public Task<MemberBalanceResult?> MemberBalanceAsync(IDbSession session, string caseNo, int version, decimal amount, bool apply) =>
        session.Connection.ProcFirstOrDefaultAsync<MemberBalanceResult>("genisis.WorksheetSave_MemberBalance", new { cas = caseNo, version, apply, amount }, session.Transaction);
}

/// <summary>
/// Worksheet Adjustment's Worksheet tab and Save (<c>FGrid_Click</c> and <c>cmdApprove_Click</c> of <c>frmWorksheetAdj2013</c>): limits typed into the saved grid of a version are worked out into the approved and member
/// columns and the summary rows, and Save writes them back to the version (the limits, approved and member rows, the Y/N row and the version's totals) and moves the member's available limit by the change in
/// what the worksheet approves. The excess letter is not written again.
/// </summary>
public class AdjustmentWorksheetService(
    IDbSessions sessions, IAdjustmentWorksheetRepository repository, IEnquiryRepository enquiry, IPlanTermsRepository terms, IPlanBenefitRepository planBenefits, ILogger<AdjustmentWorksheetService> log)
{
    private const string NotFound = "Record not found!";

    private sealed record Worked(AdjustmentState State, List<EnquiryBenefit> Rows, WorksheetEvaluation Grid, WorksheetFinal Final, bool Changed);

    private async Task<Worked> WorkAsync(IDbSession session, string cas, int version, IReadOnlyCollection<LimitEdit>? edits)
    {
        if (version < 1) throw new WorksheetException("Please select a version nombor!");
        var state = await repository.StateAsync(session, cas, version) ?? throw new NotFoundException(NotFound);
        LimitEditRules.CheckEditable(state.Claimability, edits?.Where((e) => LimitEditRules.Text(e.Text) is not null).ToList());
        var rows = await enquiry.BenefitsAsync(session, cas, version, version);
        var saved = AdjustmentWorksheetRules.SavedGrid(rows);
        var (grid, final, changed) = AdjustmentWorksheetRules.Work(saved, state, await terms.TermsAsync(session, cas, version), edits);
        return new Worked(state, rows, grid, final, changed);
    }

    /// <summary>
    /// The grid of a version, worked out again with the limits typed (none: as saved). Nothing is written. Throws <see cref="NotFoundException"/> when the version does not exist and the desktop's
    /// "Please Check Claimability!" when limits were typed for a case whose claimability does not allow it.
    /// </summary>
    public async Task<AdjustmentWorksheet> GetAsync(string caseNo, int version, IReadOnlyCollection<LimitEdit>? edits)
    {
        await using var session = await sessions.OpenAsync();
        var w = await WorkAsync(session, caseNo.Trim(), version, edits);
        var plan = PlanLimitRules.Entitlements(await planBenefits.BenefitsAsync(session, caseNo.Trim(), version));
        return new AdjustmentWorksheet
        {
            Lines = AdjustmentWorksheetRules.Lines(w.Grid, w.Rows, plan, w.State.Claimability), Totals = w.Grid.Totals, Changed = w.Changed,
            Summary = new CalculationSummary(w.Final.SumApproved, w.Final.CoPayment, w.Final.LimitExceeded, w.Final.TotalApproved, w.State.PreviousBalance),
            LimitsEditable = LimitEditRules.Editable(w.State.Claimability), Blocked = AdjustmentWorksheetRules.Blocked(w.State),
        };
    }

    /// <summary>
    /// Save: the checks in the desktop's order (the first problem is thrown as a <see cref="WorksheetException"/>), "Are you sure?" without <c>Confirmed</c> (nothing written), then the version written in one transaction.
    /// </summary>
    public async Task<AdjustmentWorksheetResult> SaveAsync(string caseNo, int version, AdjustmentWorksheetRequest request, string userCode)
    {
        var cas = caseNo.Trim();
        await using var session = await sessions.BeginAsync();
        if (version < 1) throw new WorksheetException("Please select a version nombor!");
        var state = await repository.StateAsync(session, cas, version) ?? throw new NotFoundException(NotFound);
        if (AdjustmentWorksheetRules.Problem(state, request.Limits) is { } problem) throw new WorksheetException(problem);
        var w = await WorkAsync(session, cas, version, request.Limits);
        var change = w.Final.FinalApprove - state.FinalApprove;
        if (change != 0m && await repository.MemberBalanceAsync(session, cas, version, change, false) is { Unsupported: true } unsupported)
            throw new WorksheetException($"This worksheet cannot be adjusted here yet: {unsupported.Reason}.");
        if (!request.Confirmed) return new AdjustmentWorksheetResult(false, RegistrationMessages.AreYouSure, null, []);

        var flat = WorksheetRows.Flat(state.PlanCode?.Trim() is { Length: > 0 } plan ? plan[..1] : null, state.PayorCode?.Trim() is { Length: > 1 } payor ? payor[..2] : state.PayorCode);
        var typed = request.Limits.Where((e) => LimitEditRules.Text(e.Text) is not null).Select((e) => e.Slot).ToHashSet();
        foreach (var table in new[] { 'L', 'A', 'M' }) await repository.WriteGridAsync(session, cas, version, table, AdjustmentWorksheetRules.Cells(w.Grid, flat, typed, table));
        await repository.WritePayMbmStatusAsync(session, cas, version, PayMbmStatusRow.Build(w.Grid, flat));
        await repository.WriteTotalsAsync(session, cas, version, WorksheetRows.ClaimTotals(w.Grid, w.Final, WorksheetRows.CashType(state.PayTo)));
        MemberBalanceResult? balance = null;
        if (change != 0m) balance = await repository.MemberBalanceAsync(session, cas, version, change, true);
        await session.CommitAsync();
        log.LogInformation("Worksheet {Case} version {Version}: {Count} limits changed by {User}, final approve {Before} -> {After}", cas, version, typed.Count, userCode, state.FinalApprove, w.Final.FinalApprove);
        return new AdjustmentWorksheetResult(true, null, balance, [AdjustmentWorksheetRules.NoteExcessLetter]);
    }
}
