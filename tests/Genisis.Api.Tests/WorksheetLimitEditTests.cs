using Dapper;
using Genisis.Api.Common;
using Genisis.Api.Data;
using Genisis.Api.Invoice;
using Genisis.Api.Worksheet;
using Genisis.Api.Worksheet.Adjustment;
using Genisis.Api.Worksheet.Calculation;
using Genisis.Api.Worksheet.Engine;
using Genisis.Api.Worksheet.Enquiry;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;

namespace Genisis.Api.Tests;

/// <summary>Limits typed into the worksheet grid (FGrid_Click of frmWorksheetRegGST2015 and frmWorksheetAdj2013): the rules that need no database.</summary>
public class WorksheetLimitEditRulesTests
{
    [Theory]
    [InlineData("500", "500.00")]
    [InlineData("1234.5", "1,234.50")]
    [InlineData(" 2,000 ", "2,000.00")]
    [InlineData("-5", "(5.00)")]
    [InlineData("0", "0.00")]
    [InlineData("full", "FULL")]
    [InlineData("abc", "ABC")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void The_limit_cell_takes_an_amount_formatted_and_text_in_capitals(string? typed, string? expected) => Assert.Equal(expected, LimitEditRules.Text(typed));

    [Theory]
    [InlineData(800, "500", false, 500)]
    [InlineData(300, "500", false, 300)]
    [InlineData(300, "FULL", false, 300)]
    [InlineData(300, "-", false, 300)]
    [InlineData(300, "ABC", false, 300)]
    [InlineData(0, "200", false, 0)]
    [InlineData(0, "200", true, 200)]
    [InlineData(100, "200", true, 100)]
    [InlineData(-50, "-20", false, -20)]
    public void The_approved_cell_holds_the_actual_to_an_amount_and_lets_text_through(decimal actual, string typed, bool payMember, decimal expected) =>
        Assert.Equal(expected, LimitEditRules.Approved(actual, typed, payMember));

    [Fact]
    public void The_desktop_asks_to_increase_the_approval_only_for_an_amount_on_a_row_with_nothing_invoiced()
    {
        Assert.True(LimitEditRules.AsksToIncrease("200", 0m));
        Assert.False(LimitEditRules.AsksToIncrease("200", 10m));
        Assert.False(LimitEditRules.AsksToIncrease("0", 0m));
        Assert.False(LimitEditRules.AsksToIncrease("FULL", 0m));
    }

    [Theory]
    [InlineData("AA", true)]
    [InlineData("SA", true)]
    [InlineData(null, true)]
    [InlineData("RR", false)]
    [InlineData("cc", false)]
    [InlineData("NN", false)]
    [InlineData("NR", false)]
    [InlineData("PR", false)]
    public void Limits_are_typed_only_when_the_claimability_allows(string? claimability, bool editable)
    {
        Assert.Equal(editable, LimitEditRules.Editable(claimability));
        List<LimitEdit> one = [new() { Slot = 1, Text = "10" }];
        if (editable) LimitEditRules.CheckEditable(claimability, one);
        else Assert.Equal(LimitEditRules.CheckClaimability, Assert.Throws<BusinessRuleException>(() => LimitEditRules.CheckEditable(claimability, one)).Message);
        LimitEditRules.CheckEditable(claimability, []);
    }

    private static WorksheetEvaluation Grid(params WorksheetLine[] lines) =>
        new([.. lines], new WorksheetTotals(lines.Sum((l) => l.Actual), lines.Sum((l) => l.Approved), lines.Sum((l) => l.ToHospital), lines.Sum((l) => l.ToMember)));

    [Fact]
    public void A_typed_limit_works_the_row_and_the_totals_out_again_and_leaves_the_other_rows()
    {
        var grid = Grid(new WorksheetLine(1, 800m, "500.00", 500m, 800m, -300m), new WorksheetLine(3, 100m, "FULL", 100m, 100m, 0m), new WorksheetLine(15, 0m, "-", 0m, 0m, 0m));
        Assert.Same(grid, LimitEditRules.Apply(grid, [new LimitEdit { Slot = 1, Text = " " }]));

        var edited = LimitEditRules.Apply(grid, [new LimitEdit { Slot = 1, Text = "600" }, new LimitEdit { Slot = 1, Text = "700" }, new LimitEdit { Slot = 15, Text = "250", PayMember = true }]);
        Assert.Equal(new WorksheetLine(1, 800m, "700.00", 700m, 800m, -100m), edited.Lines[0]);
        Assert.Equal(grid.Lines[1], edited.Lines[1]);
        Assert.Equal(new WorksheetLine(15, 0m, "250.00", 250m, 0m, 250m), edited.Lines[2]);
        Assert.Equal(new WorksheetTotals(900m, 1050m, 900m, 150m), edited.Totals);
        Assert.True(PayMbmStatusRow.Flag(edited.Lines[2]));
    }

    [Fact]
    public void A_calculation_with_typed_limits_works_the_summary_out_again_against_the_balance()
    {
        var grid = Grid(new WorksheetLine(1, 800m, "500.00", 500m, 800m, -300m));
        var calc = new WorksheetCalculation(grid, WorksheetRules.Final(grid, 0m, 600m), new Dictionary<int, string> { [1] = "500.00" }, 600m, 0m, 2m, 0m, true);
        Assert.Same(calc, LimitEditRules.Apply(calc, []));
        var edited = LimitEditRules.Apply(calc, [new LimitEdit { Slot = 1, Text = "FULL" }]);
        Assert.Equal(800m, edited.Final.SumApproved);
        Assert.Equal(-200m, edited.Final.LimitExceeded);
        Assert.Equal(600m, edited.Final.TotalApproved);
        Assert.Equal("FULL", edited.Limits[1]);
    }

    [Fact]
    public void The_validator_takes_rows_1_to_29_and_limits_the_column_can_hold()
    {
        var v = new LimitEditsRequestValidator();
        Assert.True(v.Validate(new LimitEditsRequest { Limits = [new() { Slot = 29, Text = "1,000,000.00" }] }).IsValid);
        Assert.False(v.Validate(new LimitEditsRequest { Limits = [new() { Slot = 30, Text = "1" }] }).IsValid);
        Assert.False(v.Validate(new LimitEditsRequest { Limits = [new() { Slot = 1, Text = "SIXTEEN LETTERS!" }] }).IsValid);
        Assert.False(new AdjustmentWorksheetRequestValidator().Validate(new AdjustmentWorksheetRequest { Limits = [new() { Slot = 0, Text = "1" }] }).IsValid);
        Assert.False(new RegistrationRequestValidator().Validate(new RegistrationRequest { Limits = [new() { Slot = 0, Text = "1" }] }).IsValid);
    }

    private static AdjustmentState State(bool last = true, bool bordxed = false, string claimability = "AA", int invoices = 1, int diagnoses = 1) => new()
    {
        LastVersion = last, Bordxed = bordxed, Claimability = claimability, InvoiceCount = invoices, FinalDiagnosisCount = diagnoses,
        CoPayment = 5m, LimitExceeded = 0m, TotalApproved = 495m, FinalApprove = 495m, PreviousBalance = 10000m,
    };

    [Fact]
    public void Adjustment_save_checks_in_the_desktops_order()
    {
        List<LimitEdit> typed = [new() { Slot = 1, Text = "10" }];
        Assert.Equal(AdjustmentWorksheetRules.NothingTyped, AdjustmentWorksheetRules.Problem(State(), [new() { Slot = 1, Text = "" }]));
        Assert.Equal(AdjustmentWorksheetRules.NotLastVersion, AdjustmentWorksheetRules.Problem(State(last: false, bordxed: true), typed));
        Assert.Equal(AdjustmentWorksheetRules.Bordxed, AdjustmentWorksheetRules.Problem(State(bordxed: true, claimability: "RR"), typed));
        Assert.Equal(LimitEditRules.CheckClaimability, AdjustmentWorksheetRules.Problem(State(claimability: "RR", invoices: 0), typed));
        Assert.Equal(AdjustmentWorksheetRules.NoInvoice, AdjustmentWorksheetRules.Problem(State(invoices: 0, diagnoses: 0), typed));
        Assert.Equal(AdjustmentWorksheetRules.NoFinalDiagnosis, AdjustmentWorksheetRules.Problem(State(diagnoses: 0), typed));
        Assert.Null(AdjustmentWorksheetRules.Problem(State(), typed));
        Assert.Null(AdjustmentWorksheetRules.Blocked(State()));
    }

    [Fact]
    public void The_adjustment_grid_is_as_saved_until_a_limit_is_typed()
    {
        var saved = AdjustmentWorksheetRules.SavedGrid([
            new EnquiryBenefit { Slot = 3, Benefit = "Hospital Supplies", LimitText = "FULL", Actual = 300m, Approved = 300m, Hospital = 300m },
            new EnquiryBenefit { Slot = 1, Benefit = "Room & Board", LimitText = "200.00", Actual = 400m, Approved = 200m, Hospital = 400m, Member = -200m },
        ]);
        Assert.Equal([1, 3], saved.Lines.Select((l) => l.Slot));

        var (grid, final, changed) = AdjustmentWorksheetRules.Work(saved, State(), null, []);
        Assert.False(changed);
        Assert.Same(saved, grid);
        Assert.Equal((5m, 495m, -200m), (final.CoPayment, final.TotalApproved, final.Excess));

        (grid, final, changed) = AdjustmentWorksheetRules.Work(saved, State(), null, [new LimitEdit { Slot = 1, Text = "350" }]);
        Assert.True(changed);
        Assert.Equal(new WorksheetLine(1, 400m, "350.00", 350m, 400m, -50m), grid.Lines[0]);
        Assert.Equal((0m, 650m, 650m, -50m), (final.CoPayment, final.TotalApproved, final.FinalApprove, final.Excess));

        var cells = AdjustmentWorksheetRules.Cells(grid, false, new HashSet<int> { 1 }, 'L');
        Assert.Equal(new Dictionary<string, string> { ["CLMBoardAmt"] = "350.00" }, cells);
        Assert.Equal("350.00", AdjustmentWorksheetRules.Cells(grid, false, new HashSet<int> { 1 }, 'A')["CLMBoardAmt"]);
        Assert.Equal("-50", AdjustmentWorksheetRules.Cells(grid, false, new HashSet<int> { 1 }, 'M')["CLMBoardAmt"]);
        // Row 6 has no column in the flat layout (plan families 2 to 5, payor IB): the desktop's saveLimit does not write it.
        var six = AdjustmentWorksheetRules.Work(saved, State(), null, [new LimitEdit { Slot = 6, Text = "1" }]).Grid;
        Assert.Empty(AdjustmentWorksheetRules.Cells(six, true, new HashSet<int> { 6 }, 'L'));
    }

    [Fact]
    public void The_adjustment_grid_shows_the_plans_entitlement_beside_the_saved_limit()
    {
        List<EnquiryBenefit> rows = [
            new() { Slot = 1, BenefitCode = "101", Benefit = "Room & Board", LimitText = "384.00" },
            new() { Slot = 2, BenefitCode = "102", Benefit = "Intensive Care Unit" },
            new() { Slot = 3, BenefitCode = "103", Benefit = "Hospital Supplies & Services", LimitText = "FULL" },
            new() { Slot = 27, BenefitCode = "", Benefit = "Service Tax - R&B" },
        ];
        var grid = AdjustmentWorksheetRules.SavedGrid(rows);
        var plan = new Dictionary<string, string> { ["101"] = "@ 384.00(30)", ["103"] = "-" };

        var lines = AdjustmentWorksheetRules.Lines(grid, rows, plan, "AA");
        Assert.Equal(["@ 384.00(30)", "-", "-", null], lines.Select((l) => l.PlanEntitlement));
        Assert.Equal("384.00", lines[0].Limit);

        // The desktop dashes the column out for the claimabilities whose grid is locked, and leaves Room & Board's cell empty (its loop starts on the second row).
        Assert.Equal(["", "-", "-", null], AdjustmentWorksheetRules.Lines(grid, rows, plan, "RR").Select((l) => l.PlanEntitlement));
        Assert.Equal(["", "-", "-", null], AdjustmentWorksheetRules.Lines(grid, rows, new Dictionary<string, string>(), "AA").Select((l) => l.PlanEntitlement));
    }
}

/// <summary>Limits typed in Registration and Adjustment, written and read back, in one rolled-back transaction.</summary>
public class WorksheetLimitEditDatabaseTests(ITestOutputHelper output)
{
    private static InvoiceForm InvoiceFor(string cas, string hospital) => new()
    {
        CaseNo = cas, InvoiceNo = "ZZ-" + Guid.NewGuid().ToString("N")[..10], InvoiceDate = new DateTime(2026, 10, 5), PayTo = "H", Payee = hospital, StayType = "I", RoomType = "", ReceiptMode = "", ExcessAmount = 0, InitialAmount = 100,
        Amounts = new() { ["CLMBoardDay"] = 2, ["CLMRB"] = 100, ["CLMBoardAmt"] = 200, ["CLMServices"] = 40.5m, ["CLMPreXRay"] = 10 },
    };

    private static RegistrationService Registration(IDbSessions sessions) => new(
        sessions, new RegistrationReadRepository(), new InvoiceEntryRepository(), new PlanBenefitRepository(), new StayDaysRepository(),
        new WorksheetCalculator(sessions, new WorksheetEngineRepository(), new PlanBenefitRepository(), new PlanTermsRepository(), new BalanceLimitRepository(), new StayDaysRepository()),
        new CalculationRepository(), new AdjustmentRepository(), new RegistrationRepository(), TimeProvider.System);

    private static AdjustmentWorksheetService Adjustment(IDbSessions sessions) =>
        new(sessions, new AdjustmentWorksheetRepository(), new EnquiryRepository(), new PlanTermsRepository(), new PlanBenefitRepository(), NullLogger<AdjustmentWorksheetService>.Instance);

    private static async Task<(string Cas, string Hospital)> ACaseTheSaveCanDoAsync(IDbSession session)
    {
        var pool = (await session.Connection.QueryAsync<(string Cas, string Hospital)>(
            """
            SELECT TOP (150) RTRIM(c.CASNumber), RTRIM(c.CASHOSCode) FROM dbo.CAS c JOIN dbo.MBM m ON m.MBMNumber = c.MBMNumber JOIN dbo.PLN p ON p.PLNCode = m.PLNCode
            WHERE c.CASNumber NOT LIKE 'ZZ%' AND c.CASDischargeDate IS NOT NULL AND c.CASHOSCode IS NOT NULL AND RTRIM(c.CASClaimability) = 'AA' AND ISNULL(RTRIM(p.PLNDisIndicator), 'N') <> 'Y' AND ISNULL(RTRIM(c.LINKCASNo), '') = ''
              AND EXISTS (SELECT 1 FROM dbo.DIAFinal d WHERE d.CASNumber = c.CASNumber) AND EXISTS (SELECT 1 FROM dbo.HOS h WHERE h.HOSCode = c.CASHOSCode) AND c.CASDateAdmitted >= '2020-07-01'
              AND NOT EXISTS (SELECT 1 FROM genisis.WS_ClaimInvoice i WHERE i.CASNumber = c.CASNumber AND ISNULL(i.INVWSed, 0) = 0)
            ORDER BY ABS(CHECKSUM(c.CASNumber))
            """, transaction: session.Transaction)).ToList();
        foreach (var (cas, hospital) in pool)
            if (!Genisis.Api.Case.CaseRegistrationService.IsNamedHospital(await session.Connection.ExecuteScalarAsync<string?>(
                    "SELECT TOP (1) HOSName FROM dbo.HOS WHERE HOSCode = @hospital", new { hospital }, session.Transaction))
                && await new RegistrationRepository().CheckMemberBalanceAsync(session, new WorksheetVersionRows(new() { ["CasNumber"] = cas, ["claimversion"] = 9999, ["CLMFinalApprove"] = 100m }, [], [], [], [], [], [], [], [])) is { Unsupported: false, Reason: null })
                return (cas, hospital);
        throw new InvalidOperationException("no case the save can do in the pool");
    }

    private static Task<string?> CellAsync(IDbSession session, string table, string column, string cas, int version) =>
        session.Connection.ExecuteScalarAsync<string?>($"SELECT RTRIM({column}) FROM genisis.WS_{table} WHERE CASNumber = @cas AND CLMVersion = @version", new { cas, version }, session.Transaction);

    private static Task<decimal> ClaimAsync(IDbSession session, string column, string cas, int version) =>
        session.Connection.ExecuteScalarAsync<decimal>($"SELECT ISNULL({column}, 0) FROM genisis.WS_Claim WHERE CASNumber = @cas AND ClaimVersion = @version", new { cas, version }, session.Transaction);

    [Fact]
    public async Task A_limit_typed_in_registration_and_changed_in_adjustment_is_worked_out_saved_and_shown_by_the_enquiry()
    {
        if (TestDb.MainDb is null) return;
        await SqlScripts.EnsureDeployedAsync(TestDb.MainDb);
        await using var sessions = await SharedTransactionSessions.StartAsync();
        await using var session = await sessions.OpenAsync();
        var (cas, hospital) = await ACaseTheSaveCanDoAsync(session);
        await new InvoiceEntryService(sessions, new InvoiceRepository(), new InvoiceEntryRepository(), TimeProvider.System).SaveAsync(session, InvoiceFor(cas, hospital), "ZZTEST");
        var registration = Registration(sessions);

        // Registration: Room & Board (row 1, 200 invoiced) held to a typed 50.
        var form = await registration.PrepareAsync(cas);
        Assert.True(form.LimitsEditable);
        List<LimitEdit> typed = [new() { Slot = 1, Text = "50" }];
        var calc = await registration.CalculateAsync(cas, new LimitEditsRequest { Limits = typed });
        var board = calc.Lines.Single((l) => l.Slot == 1);
        Assert.Equal(("50.00", 200m, 50m, 200m, -150m), (board.Limit, board.Actual, board.Approved, board.ToHospital, board.ToMember));
        Assert.Equal(calc.Lines.Sum((l) => l.Approved), calc.Summary!.SumApproved);
        Assert.Equal(calc.Lines.Sum((l) => l.ToMember), calc.DueToMember);
        output.WriteLine($"{cas} version {form.Version}: plan approved {form.Summary!.SumApproved}, with the typed limit {calc.Summary.SumApproved}");

        var saved = await registration.SaveAsync(cas, new RegistrationRequest { WorksheetStatus = form.DefaultStatus, Payment = form.Defaults, Limits = typed, Confirmed = true }, "ZZTEST");
        Assert.True(saved.Saved);
        var version = saved.Version!.Value;
        Assert.Equal("50.00", await CellAsync(session, "ClaimLimit", "CLMBoardAmt", cas, version));
        Assert.Equal("50.00", await CellAsync(session, "ClaimApprove", "CLMBoardAmt", cas, version));
        Assert.Equal(calc.Summary.TotalApproved, await ClaimAsync(session, "CLMTotalApproved", cas, version));

        // Enquiry: the limit as saved, text and all.
        var enquiry = await new EnquiryService(sessions, new EnquiryRepository(), NullLogger<EnquiryService>.Instance).GetAsync(cas, new EnquiryQuery { Version = version.ToString() });
        Assert.Equal("50.00", enquiry.Benefits.Single((b) => b.Slot == 1).LimitText);

        // Adjustment: the version as saved, then Hospital Supplies (row 3, 40.50 invoiced) held to 20.
        var adjustment = Adjustment(sessions);
        var shown = await adjustment.GetAsync(cas, version, null);
        Assert.False(shown.Changed);
        Assert.Null(shown.Blocked);
        Assert.Equal(calc.Summary.TotalApproved, shown.Summary.TotalApproved);
        Assert.Equal("50.00", shown.Lines.Single((l) => l.Slot == 1).Limit);

        List<LimitEdit> change = [new() { Slot = 3, Text = "20" }];
        var worked = await adjustment.GetAsync(cas, version, change);
        Assert.True(worked.Changed);
        var services = worked.Lines.Single((l) => l.Slot == 3);
        Assert.Equal(("20.00", 40.5m, 20m, 40.5m, -20.5m), (services.Limit, services.Actual, services.Approved, services.ToHospital, services.ToMember));
        Assert.Equal(shown.Totals.Approved - shown.Lines.Single((l) => l.Slot == 3).Approved + 20m, worked.Totals.Approved);

        var before = await ClaimAsync(session, "CLMFinalApprove", cas, version);
        var limitBefore = await CellAsync(session, "ClaimLimit", "CLMServices", cas, version);
        var asked = await adjustment.SaveAsync(cas, version, new AdjustmentWorksheetRequest { Limits = change }, "ZZTEST");
        Assert.Equal((false, RegistrationMessages.AreYouSure), (asked.Saved, asked.Confirm));
        Assert.Equal(limitBefore, await CellAsync(session, "ClaimLimit", "CLMServices", cas, version));
        Assert.Equal(before, await ClaimAsync(session, "CLMFinalApprove", cas, version));
        var done = await adjustment.SaveAsync(cas, version, new AdjustmentWorksheetRequest { Limits = change, Confirmed = true }, "ZZTEST");
        Assert.True(done.Saved);
        Assert.Equal("20.00", await CellAsync(session, "ClaimLimit", "CLMServices", cas, version));
        Assert.Equal("20.00", await CellAsync(session, "ClaimApprove", "CLMServices", cas, version));
        Assert.Equal("-20.5", await CellAsync(session, "ClaimMember", "CLMServices", cas, version));
        Assert.Equal("50.00", await CellAsync(session, "ClaimLimit", "CLMBoardAmt", cas, version));
        Assert.Equal(worked.Summary.TotalApproved, await ClaimAsync(session, "CLMTotalApproved", cas, version));
        Assert.Equal(worked.Summary.TotalApproved, await ClaimAsync(session, "CLMFinalApprove", cas, version));
        output.WriteLine($"final approve {before} -> {worked.Summary.TotalApproved}; member limit {done.MemberBalance?.Before} -> {done.MemberBalance?.After}");
        if (worked.Summary.TotalApproved != before)
        {
            Assert.NotNull(done.MemberBalance);
            Assert.True(done.MemberBalance!.Applied);
            Assert.Equal(done.MemberBalance.Before - (worked.Summary.TotalApproved - before), done.MemberBalance.After);
        }

        var reread = await adjustment.GetAsync(cas, version, null);
        Assert.Equal(worked.Summary.TotalApproved, reread.Summary.TotalApproved);
        Assert.Equal(20m, reread.Lines.Single((l) => l.Slot == 3).Approved);

        var nothing = await Assert.ThrowsAsync<WorksheetException>(() => adjustment.SaveAsync(cas, version, new AdjustmentWorksheetRequest(), "ZZTEST"));
        Assert.Equal(AdjustmentWorksheetRules.NothingTyped, nothing.Message);
        await Assert.ThrowsAsync<NotFoundException>(() => adjustment.GetAsync(cas, version + 1, null));
    }

    [Fact]
    public async Task The_enquiry_shows_a_saved_limit_that_is_not_an_amount()
    {
        if (TestDb.MainDb is null) return;
        await SqlScripts.EnsureDeployedAsync(TestDb.MainDb);
        await using var sessions = await SharedTransactionSessions.StartAsync();
        await using var session = await sessions.OpenAsync();
        var row = await session.Connection.QueryFirstOrDefaultAsync<(string Cas, short Version)>(
            "SELECT TOP (1) RTRIM(l.CASNumber), l.CLMVersion FROM genisis.WS_ClaimLimit l WHERE RTRIM(l.CLMServices) = 'FULL' AND NOT EXISTS (SELECT 1 FROM genisis.WS_ClaimLimit n WHERE n.CASNumber = l.CASNumber AND n.CLMVersion > l.CLMVersion) ORDER BY l.CASNumber DESC",
            transaction: session.Transaction);
        if (row.Cas is null) return;
        var result = await new EnquiryService(sessions, new EnquiryRepository(), NullLogger<EnquiryService>.Instance).GetAsync(row.Cas, new EnquiryQuery { Version = row.Version.ToString() });
        var services = result.Benefits.Single((b) => b.Slot == 3);
        Assert.Equal("FULL", services.LimitText);
        Assert.Equal(0m, services.Limit ?? 0m);
    }
}
