using System.Text.RegularExpressions;
using System.Xml.Linq;
using Genisis.Api.Authorize.ClaimTracking;
using Genisis.Api.Authorize.Dcu;
using Genisis.Api.Common;

namespace Genisis.Api.Tests;

/// <summary>Authorize Claims &gt; Claim Tracking &gt; Claim Report 1 to 4: the catalog, the criteria and the CLM Value Control cells.</summary>
public partial class ClaimTrackingTests
{
    private static DcuRow Row(params (string Key, object? Value)[] values) => new(values.ToDictionary(v => v.Key, v => v.Value));

    [GeneratedRegex(@"^\s*\((\d+), (\d+), N'", RegexOptions.Multiline)]
    private static partial Regex RunCase();

    [GeneratedRegex(@"\(N'(\w+)', N'\w+'\)")]
    private static partial Regex WhereKey();

    [GeneratedRegex(@"^\s*\(N'(\w+)', N'", RegexOptions.Multiline)]
    private static partial Regex Report1Case();

    [Fact]
    public void Report_3_has_its_five_lists_and_report_4_its_three()
    {
        var f3 = ClaimTrackingService.FormOf(3);
        Assert.Equal(["By Invoice No", "By Case No", "By Claim No"], f3.Reports.Where(r => r.TypeIndex == 0).Select(r => r.Selection));
        Assert.Equal(["Date", "CLM Value Control", "Bordx"], f3.Reports.Select(r => r.Type).Distinct());
        var f4 = ClaimTrackingService.FormOf(4);
        Assert.Equal(["Cases & Worksheets", "Cases without Worksheets", "Cases without Worksheets (Shorter ver.)"], f4.Reports.Select(r => r.Selection));
        Assert.Equal(31, f4.Find(0, 0)!.Columns.Count);
        Assert.Equal(26, f4.Find(0, 1)!.Columns.Count);
        Assert.Equal(12, f4.Find(0, 2)!.Columns.Count);
        Assert.Throws<NotFoundException>(() => ClaimTrackingService.FormOf(9));
    }

    [Fact]
    public void Every_list_runs_a_known_case_and_every_field_is_read_by_the_where_function()
    {
        var sql = File.ReadAllText(Path.Combine(SqlScripts.Root, "sql", "main", "770_claim_tracking.sql"));
        var cases = RunCase().Matches(sql).Select(m => (int.Parse(m.Groups[1].Value), m.Groups[2].Value)).ToHashSet();
        var report1 = Report1Case().Matches(File.ReadAllText(Path.Combine(SqlScripts.Root, "sql", "main", "771_claim_report1.sql"))).Select(m => (1, m.Groups[1].Value)).ToHashSet();
        cases.UnionWith(report1);
        var where = WhereKey().Matches(sql).Select(m => m.Groups[1].Value).ToHashSet();
        string[] kinds =
        [
            "text", "money", "date", "claimNo", "duration", "icd", "abs", "rowNo", "blank", "ratio", "perDay", "dayRatio", "combinedIcd", "backToBack", "yearMonth", "notYetBordx", "bordxed",
        ];
        foreach (var form in ClaimTrackingCatalog.Instance.Forms)
        {
            foreach (var report in form.Reports)
            {
                Assert.Contains((form.Form, report.Case), cases);
                if (report.DurationCase is { } d) Assert.Contains((form.Form, d), cases);
                if (report.PivotCase is { } p) Assert.Contains((form.Form, p), cases);
                if (!report.ValueControl) Assert.NotEmpty(report.Columns);
                Assert.All(report.Columns, c => Assert.Contains(c.Kind, kinds));
                foreach (var field in form.FieldsOf(report)) Assert.NotEmpty(ClaimTrackingCriteria.KeysOf(field));
            }
        }

        // the simple criteria of the function are those the API knows (the special ones are read by name)
        Assert.All(where, k => Assert.True(ClaimTrackingCriteria.Kinds.ContainsKey(k) || ClaimTrackingCriteria.Kinds.ContainsKey(k + "From"), k));
    }

    [Fact]
    public void Only_the_fields_of_the_list_are_sent_and_values_are_checked()
    {
        var f3 = ClaimTrackingService.FormOf(3);
        var byCase = f3.Find(0, 1)!;
        var values = new Dictionary<string, string?>
        {
            ["healthType"] = "N", ["planFrom"] = " A1 ", ["doaFrom"] = "2024-01-31", ["dayInsuredTo"] = "7", ["blankDoctor"] = "true", ["blankPlan"] = "false",
            ["payTo"] = "H", ["claimPending"] = "Y", ["agentCode"] = "",
        };
        var xml = XElement.Parse(ClaimTrackingCriteria.Xml(values, f3.FieldsOf(byCase)));
        Assert.Equal(new[] { "blankDoctor", "dayInsuredTo", "doaFrom", "healthType", "planFrom" }, xml.Elements().Select(e => e.Name.LocalName).Order());
        Assert.Equal("A1", xml.Element("planFrom")!.Value);

        // the invoice list has Pay To and Clm Pending; the case list does not
        var byInvoice = XElement.Parse(ClaimTrackingCriteria.Xml(values, f3.FieldsOf(f3.Find(0, 0)!)));
        Assert.Equal("H", byInvoice.Element("payTo")!.Value);
        Assert.Equal("Y", byInvoice.Element("claimPending")!.Value);

        Assert.Throws<BusinessRuleException>(() => ClaimTrackingCriteria.Xml(new Dictionary<string, string?> { ["doaFrom"] = "31/01/2024" }, ["doa"]));
        Assert.Throws<BusinessRuleException>(() => ClaimTrackingCriteria.Xml(new Dictionary<string, string?> { ["dayInsuredFrom"] = "x" }, ["dayInsured"]));
        Assert.Throws<BusinessRuleException>(() => ClaimTrackingCriteria.Xml(new Dictionary<string, string?> { ["healthType"] = "N' OR 1=1" }, ["healthType"]));
    }

    [Fact]
    public void Report_4_has_the_case_pending_box_and_no_bordx_boxes()
    {
        var f4 = ClaimTrackingService.FormOf(4);
        var keys = f4.FieldsOf(f4.Find(0, 0)!).SelectMany(ClaimTrackingCriteria.KeysOf).ToList();
        Assert.Contains("casePending", keys);
        Assert.Contains("blankPending", keys);
        Assert.DoesNotContain("bordxNoFrom", keys);
        Assert.DoesNotContain("dayInsuredFrom", keys);
        Assert.Equal(["memberType", "supplementaryType", "blankMemberType"], ClaimTrackingCriteria.KeysOf("memberType"));
    }

    [Fact]
    public void Value_control_checks_the_hospital_invoice_against_what_was_paid()
    {
        var rows = ClaimTrackingEngine.ValueControl(
        [
            Row(("CASNumber", "AC1"), ("ClaimVersion", 1), ("ClaimCloseDate", new DateTime(2024, 3, 5)), ("INVPayTo", "H"), ("INVAmount", 1000m), ("CLMExcess", 50m), ("INVPaidByMem", 100m),
                ("CLMPayableByMedix2H", 900m), ("CLMReimburse", 0m), ("CLMTotalActual", 1000m)),
            Row(("CASNumber", "AC2"), ("ClaimVersion", 2), ("INVPayTo", "M"), ("CLMReimburse", 300m), ("CLMTotalActual", 300m)),
        ]);
        Assert.Equal(["AC1-1", "05/03/2024", "1,000.00", "50.00", "100.00", "900.00", "0.00", "1,000.00", "900.00", "0.00", "900.00", "0.00", "0.00", "0.00", "-100.00"], rows[0]);
        Assert.Equal("", rows[1][2]);
        Assert.Equal(["300.00", "0.00", "0.00", "0.00"], rows[1][10..14]);
        Assert.Equal(15, ClaimTrackingEngine.ValueControlHeaders.Length);
    }

    [Fact]
    public void Report_1_has_its_27_report_types_for_claim_and_case()
    {
        var f1 = ClaimTrackingService.FormOf(1);
        Assert.Equal(["claim", "case"], f1.Modes);
        Assert.Equal(97, f1.Reports.Count(r => r.Mode == "claim"));
        Assert.Equal(97, f1.Reports.Count(r => r.Mode == "case"));
        Assert.Equal(27, f1.Reports.Select(r => r.TypeIndex).Distinct().Count());
        Assert.Null(f1.Find(12, 0));
        var hosTop = f1.Find(12, 5, "claim")!;
        Assert.Equal(("HOSTop20", "Top 20 by Amount", "92r"), (hosTop.Routine, hosTop.Selection, hosTop.Case));
        var insCase = f1.Find(13, 0, "case")!;
        Assert.Equal(["PAYCode", "INSCode"], insCase.DurationKeys);
        Assert.Equal("10d", insCase.DurationCase);
        // the Claim-only boxes are not on the Case lists; Premium Mode is on none (its column is not in the view)
        Assert.Contains("bordxNo", f1.FieldsOf(f1.Find(13, 0, "claim")!));
        Assert.DoesNotContain("bordxNo", f1.FieldsOf(insCase));
        Assert.DoesNotContain("dow", f1.FieldsOf(f1.Find(19, null, "claim")!));
        // Bordx is PIAM for Case
        Assert.Equal(("Bordx", "Individual Policies"), (f1.Find(19, 0, "case")!.Type, f1.Find(19, 0, "case")!.Selection));
    }

    [Fact]
    public void Report_1_criteria_are_checked()
    {
        var xml = XElement.Parse(ClaimTrackingCriteria.Xml(
            new Dictionary<string, string?> { ["race"] = "C", ["state"] = "KUALA LUMPUR", ["actualFrom"] = "1,000.50", ["policyStatusGroup"] = "5", ["blankDow"] = "true" },
            ["race", "state", "actual", "policyStatusGroup", "dow"]));
        Assert.Equal("1000.50", xml.Element("actualFrom")!.Value);
        Assert.Equal("KUALA LUMPUR", xml.Element("state")!.Value);
        Assert.Throws<BusinessRuleException>(() => ClaimTrackingCriteria.Xml(new Dictionary<string, string?> { ["approvedTo"] = "lots" }, ["approved"]));

        var month = new ClaimTrackingReport { Check = "sameMonthDoa" };
        Assert.Throws<BusinessRuleException>(() => ClaimTrackingEngine.Check(month, new Dictionary<string, string?> { ["doaFrom"] = "2024-01-01" }));
        Assert.Throws<BusinessRuleException>(() => ClaimTrackingEngine.Check(month, new Dictionary<string, string?> { ["doaFrom"] = "2024-01-01", ["doaTo"] = "2024-02-01" }));
        ClaimTrackingEngine.Check(month, new Dictionary<string, string?> { ["doaFrom"] = "2024-01-01", ["doaTo"] = "2024-01-31" });
        Assert.Throws<BusinessRuleException>(() => ClaimTrackingEngine.Check(new ClaimTrackingReport { Check = "year" }, null));
    }

    [Fact]
    public void Report_1_special_lists()
    {
        var bands = ClaimTrackingEngine.DurationBands([Row(("Duration", 3), ("TotalClaims", 2), ("TotalApproved", 100m)), Row(("Duration", 45), ("TotalClaims", 1), ("TotalApproved", 50m), ("CLMBTBGAmt", -5m))]);
        Assert.Equal(["< 14 days", "2", "100.00", "", "0.00"], bands[0]);
        Assert.Equal(["", ""], bands[1][1..3]);
        Assert.Equal("-5.00", bands[2][4]);

        var daily = ClaimTrackingEngine.DailyPivot(
            [Row(("PAYCode", "AH"), ("CLMBTBGAmt", -3m)), Row(("PAYCode", ""))],
            [Row(("PAYCode", "AH"), ("CASDateAdmitted", new DateTime(2024, 1, 2)), ("Total", 4)), Row(("PAYCode", "AH"), ("CASDateAdmitted", new DateTime(2024, 1, 1)), ("Total", 1))],
            "CASDateAdmitted");
        Assert.Single(daily);
        Assert.Equal(["AH", "01/01/2024-Monday", "1", "02/01/2024-Tuesday", "4"], daily[0][..5]);
        Assert.Equal("3.00", daily[0][63]);

        var ytd = ClaimTrackingEngine.MonthPivot([Row(("PAYCode", "AH"))], [Row(("PAYCode", "AH"), ("Month", 3), ("TotalCases", 7))]);
        Assert.Equal("7", ytd[0][3]);
        Assert.Equal("0.00", ytd[0][13]);

        var rem = ClaimTrackingEngine.Reminders(
        [
            Row(("CASNumber", "AC1"), ("REMVersion", 1), ("REMNumber", 0), ("REMDate", new DateTime(2024, 1, 5))),
            Row(("CASNumber", "AC1"), ("REMVersion", 1), ("REMNumber", 2), ("REMDate", new DateTime(2024, 2, 5)), ("BordxStatus", "B")),
            Row(("CASNumber", "AC1"), ("REMVersion", 2), ("REMNumber", 0), ("REMDate", new DateTime(2024, 3, 5))),
        ]);
        Assert.Equal(2, rem.Count);
        Assert.Equal(["05/01/2024", "", "05/02/2024", ""], rem[0][8..12]);
        Assert.Equal("Null", rem[0][6]);
    }

    [Fact]
    public void Report_1_cells()
    {
        var definition = new DcuReportDefinition
        {
            Columns =
            [
                new() { Kind = "rowNo" }, new() { Kind = "abs", Field = "B", Zero = "0.00" }, new() { Kind = "perDay", Field = "A" }, new() { Kind = "dayRatio", Field = "N" },
                new() { Kind = "combinedIcd" }, new() { Kind = "backToBack" }, new() { Kind = "ratio", Num = "A", Den = "N", Decimals = 2 }, new() { Kind = "text", Field = "X", Alt = ["Y"] },
            ],
        };
        var cells = DcuReportEngine.Build(definition,
            [Row(("B", -12.5m), ("A", 100m), ("NoofDay", 4), ("N", 3), ("FirstDiag", "A01 "), ("FinalDiag3", "C03"), ("Pay2MBM", 20m), ("Pay2HOS", 5m), ("Y", "y"))],
            new DcuLookupData(new Dictionary<string, decimal>(), new Dictionary<string, string>(), new Dictionary<string, (decimal?, decimal?)>()));
        Assert.Equal(["1", "12.50", "25.00", "1", "A01/C03", "(20.00)", "33.33", "y"], cells[0]);
    }
}
