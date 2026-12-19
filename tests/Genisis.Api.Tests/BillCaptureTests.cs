using Dapper;
using Genisis.Api.Data;
using Genisis.Api.Invoice;
using Genisis.Api.Invoice.BillCapture;
using Genisis.Api.Maintenance.BillTemplates;
using Microsoft.AspNetCore.Http;

namespace Genisis.Api.Tests;

/// <summary>Upload Bill and Bill Templates: the reader on OCR text made up for the test, the template's checks and the bill's checks against the case.</summary>
public class BillReaderTests
{
    /// <summary>A page of printed lines; "|" splits a line into the pieces OCR finds.</summary>
    private static OcrPage Page(int page, params string[] lines) =>
        new(page, true, 1000, lines.Length * 40, lines.SelectMany((line, i) => line.Split('|').Select((t, k) => new OcrRegion(t.Trim(), 20 + k * 150, i * 40, 140, 30))).ToList());

    private static OcrDocument Document(params OcrPage[] pages) => new(pages.Length, pages.ToList());

    /// <summary>A bill laid out as Sunway prints it: section totals and a grand total over gross, discount, tax and allocated amount.</summary>
    private static readonly OcrPage Sunway = Page(1,
        "PATIENT BILL",
        "FORMAT : SUMMARY",
        "BILL NO|:|SMC-IP 10000001",
        "BILL DATE|:|21/06/2026",
        "GL REFERENCE NO|:|LZZ00000042-1",
        "ADMISSION DATE & TIME|:|15/06/2026|11:12 AM",
        "DISCHARGE DATE AND TIME|8|21/06/2026|10:14 AM",
        "ROOM CHARGES",
        "1-1044 2 BEDDED DELUXE|210.00|42.00|0.00|168.00",
        "Total ROOM CHARGES|1,635.00|327.00|0.00|1,308.00",
        "DRUGS FORMULARY|9,681.25|968.07|0.00|8,713.18",
        "DRUGS FORMULARY II|2,397.66|239.53|0.00|2,158.13",
        "TotaI HOSPITAL MEDICAL SERVICES|23,004.26|1,334.83|0.00|21,669.43",
        "Total CONSULTANT(S) FEES|2,872.00|0.00|0.00|2,872.00",
        "GRAND TOTAL|27,511.26|1,661.83|0.00|25,849.43");

    private static BillRules SunwayRules() => new()
    {
        PageMarker = "FORMAT : SUMMARY",
        Header = new() { BillNo = "BILL NO", BillDate = "BILL DATE", GlRef = "GL REFERENCE NO", Admitted = "ADMISSION DATE", Discharged = "DISCHARGE DATE", GrandTotal = "GRAND TOTAL" },
        Lines =
        [
            new() { Text = "Total ROOM CHARGES", Field = "CLMBoardAmt" },
            new() { Text = "Total HOSPITAL MEDICAL SERVICES", Field = "CLMServices" },
            new() { Text = "Total CONSULTANT(S) FEES", Field = "CLMInHosFees" },
        ],
    };

    [Fact]
    public void A_sunway_bill_gives_its_header_and_its_totals_add_up()
    {
        var reading = BillReader.Read(Document(Sunway), SunwayRules());

        Assert.Equal(new BillHeader("SMC-IP 10000001", new DateTime(2026, 6, 21), "LZZ00000042-1", "ZZ00000042", new DateTime(2026, 6, 15), new DateTime(2026, 6, 21), 25849.43m), reading.Header);
        Assert.Equal(1308.00m, reading.Amounts["CLMBoardAmt"]);
        Assert.Equal(21669.43m, reading.Amounts["CLMServices"]);
        Assert.Equal(2872.00m, reading.Amounts["CLMInHosFees"]);
        Assert.Equal(25849.43m, reading.LinesTotal);
        Assert.Empty(reading.Problems);
        // OCR read "Total" as "TotaI": the rule still takes the line.
        Assert.Equal("CLMServices", reading.Lines.Single((l) => l.Text.StartsWith("TotaI", StringComparison.Ordinal)).Field);
        // Lines no rule takes are listed, not used.
        Assert.Null(reading.Lines.Single((l) => l.Text.Contains("DELUXE", StringComparison.Ordinal)).Field);
    }

    [Fact]
    public void Lines_that_do_not_add_up_to_the_total_are_said_so()
    {
        var rules = SunwayRules();
        rules.Lines.RemoveAt(2);
        var reading = BillReader.Read(Document(Sunway), rules);
        Assert.Contains("The lines used add up to 22,977.43; the bill's total is 25,849.43 (difference 2,872.00).", reading.Problems);
    }

    [Fact]
    public void Hospital_supplies_detail_adds_into_hospital_supplies_and_services()
    {
        var rules = SunwayRules();
        rules.Lines[1] = new() { Text = "DRUGS FORMULARY", Field = "CLMPharmacyHSS" };
        rules.Lines.Add(new() { Text = "DRUGS FORMULARY II", Field = "CLMPharmacyHSS" });
        var reading = BillReader.Read(Document(Sunway), rules);

        Assert.Equal(8713.18m + 2158.13m, reading.Amounts["CLMPharmacyHSS"]);
        Assert.Equal(8713.18m + 2158.13m, reading.Amounts["CLMServices"]);
        Assert.Equal(1308.00m + 8713.18m + 2158.13m + 2872.00m, reading.LinesTotal);
        var calculation = InvoiceCalculator.Calculate(reading.Amounts.ToDictionary((a) => a.Key, (a) => (decimal?)a.Value), "H", 0m, false);
        Assert.Equal(reading.LinesTotal, calculation.InvoiceAmount);
    }

    /// <summary>A bill laid out as Pantai prints it: amount, discount, gross, tax and payable; doctors' charges under headings; a rounding line and the total bill amount.</summary>
    /// <summary>A bill laid out as KPJ prints it: a title "INVOICE" above the invoice number, a tax column that says EXEMPTED, and one line per doctor and kind of fee.</summary>
    private static readonly OcrPage Kpj = Page(1,
        "INVOICE",
        "SST Registration No : C10-2508-32000027",
        "Invoice|：716581|Page|: Page 1 of 3",
        "Debtor|: 20605078001|Bill Date|: 13/7/2026 4:16:11PM",
        "Adm Date|: 6/7/2026 4:08:08PM",
        "Discharge Date|: 13/7/2026 4:16:00PM",
        "HOSPITAL",
        "SINGLE-DELUXE ROOM @ 7.00 day(s)|2,450.00|EXEMPTED|2,450.00",
        "DISCOUNT (ROOM)|-490.00|EXEMPTED|-490.00",
        "PHARMACY|4,272.00|EXEMPTED|4,272.00",
        "SUB TOTAL|6,232.00|EXEMPTED|6,232.00",
        "CONSULTANT",
        "DR MD LUKMAN MOHD MOKHTAR - CONSULTATION|235.00|EXEMPTED|235.00",
        "DR MD LUKMAN MOHD MOKHTAR - ANAESTHETIST|817.50|EXEMPTED|817.50",
        "DR SAZALI BIN SALLEH - SURGERY|2,180.00|EXEMPTED|2,180.00",
        "SUB TOTAL|3,232.50|EXEMPTED|3,232.50",
        "TOTAL BILL AMOUNT|9,464.50|EXEMPTED|9,464.50",
        "TOTAL AMOUNT TO BE PAID / REFUND :|9,464.50");

    [Fact]
    public void A_kpj_bill_reads_past_its_title_and_takes_lines_by_pattern()
    {
        var rules = new BillRules
        {
            PageMarker = "SST Registration No",
            Columns = ["gross", "net"],
            Header = new() { BillNo = "Invoice", BillDate = "Bill Date", Admitted = "Adm Date", Discharged = "Discharge Date", GrandTotal = "TOTAL BILL AMOUNT" },
            Lines =
            [
                new() { Kind = "section", Text = "HOSPITAL", Field = "CLMServices" },
                new() { Kind = "section", Text = "CONSULTANT", Field = "CLMPhysician" },
                new() { Text = "*ROOM*", Field = "CLMBoardAmt" },
                new() { Text = "SUB TOTAL*", Field = null },
                new() { Text = "TOTAL AMOUNT TO BE PAID*", Field = null },
                new() { Text = "DR * - ANAESTHETIST*", Field = "CLMAna" },
                new() { Text = "DR * - SURGERY*", Field = "CLMSurgicalAmt" },
            ],
        };

        var reading = BillReader.Read(Document(Kpj), rules);

        Assert.Equal("716581", reading.Header.BillNo);
        Assert.Equal((new DateTime(2026, 7, 13), new DateTime(2026, 7, 6), new DateTime(2026, 7, 13)), (reading.Header.BillDate, reading.Header.Admitted, reading.Header.Discharged));
        Assert.Equal(9464.50m, reading.Header.GrandTotal);
        Assert.Equal(1960m, reading.Amounts["CLMBoardAmt"]);
        Assert.Equal(4272m, reading.Amounts["CLMServices"]);
        Assert.Equal((235m, 817.50m, 2180m), (reading.Amounts["CLMPhysician"], reading.Amounts["CLMAna"], reading.Amounts["CLMSurgicalAmt"]));
        Assert.Equal(9464.50m, reading.LinesTotal);
        Assert.Empty(reading.Problems);
    }

    [Theory]
    [InlineData("DR * - CONSULTATION*", "DR MD LUKMAN MOHD MOKHTAR - CONSULTATION EXEMPTED", true)]
    [InlineData("DR * - CONSULTATION*", "CONSULTATION EXEMPTED", false)]
    [InlineData("*ROOM*", "DISCOUNT (ROOM) EXEMPTED", true)]
    [InlineData("SUB TOTAL*", "SUB TOTAL", true)]
    public void A_star_in_a_rule_stands_for_any_text(string rule, string printed, bool fits) => Assert.Equal(fits, BillReader.Pattern(rule).IsMatch(BillReader.Fold(printed)));

    private static OcrPage Pantai(int page, params string[] body) => Page(page,
        new[] { "INVOICE", "INPATIENT BILL - SUMMARY", "Bill No|: PHKL26A0000000003", "Bill Date / Time|: 27/09/2026 08:17:19", "Adm Date / Time|: 26/09/2026 05:46:48",
            "Dis Date / Time|: 26/09/2026 20:55:48|Ward/Rm/Bed/Type", "GL No|: LZZ00000043-1-NAME" }.Concat(body).ToArray());

    private static BillRules PantaiRules() => new()
    {
        PageMarker = "INPATIENT BILL - SUMMARY",
        Columns = ["gross", "discount", "other", "tax", "net"],
        Header = new() { BillNo = "Bill No", BillDate = "Bill Date / Time", GlRef = "GL No", Admitted = "Adm Date / Time", Discharged = "Dis Date / Time", GrandTotal = "TOTAL BILL AMOUNT" },
        Lines =
        [
            new() { Text = "NURSING CARE", Field = "CLMNursingCareHSS" },
            new() { Text = "ROOM AND BOARD", Field = "CLMBoardAmt" },
            new() { Text = "SUB TOTAL", Field = "" },
            new() { Text = "GRAND TOTAL", Field = "" },
            new() { Text = "ROUNDING ADJUSTMENT", Field = "CLMOthers1" },
            new() { Kind = "section", Text = "DOCTOR CHARGES", Field = "CLMInHosFees" },
            new() { Kind = "section", Text = "PROCEDURE", Field = "CLMProceduresFee" },
        ],
    };

    [Fact]
    public void A_pantai_bill_reads_headings_rounding_and_the_payable_column()
    {
        var reading = BillReader.Read(Document(
            Pantai(1, "HOSPITAL CHARGES", "NURSING CARE|545.00|16.35|528.65|0.00|528.65", "ROOM AND BOARD|180.00|36.00|144.00|0.00|144.00", "SUB TOTAL:|725.00|52.35|672.65|0.00|672.65"),
            Pantai(2, "DOCTOR CHARGES", "Doctor Name : Dr Name", "IMAGING", "RPT. FEE XRAY CHEST|13.50|0.00|13.50|0.00|13.50", "1 VIEW (PA OR AP)",
                "PROCEDURE", "[4-G4500]|G4500|435.00|0.00|435.00|0.00|435.00", "THERAPEUTIC ESOPHAGODUODENO",
                "GRAND TOTAL:|1,166.15|52.35|1,121.15|0.00|1,121.15", "ROUNDING ADJUSTMENT|0.02", "TOTAL BILL AMOUNT|1,121.17")), PantaiRules());

        Assert.Equal(("PHKL26A0000000003", "ZZ00000043", 1121.17m), (reading.Header.BillNo, reading.Header.CaseNo, reading.Header.GrandTotal));
        Assert.Equal(new DateTime(2026, 9, 26), reading.Header.Discharged);
        Assert.Equal(528.65m, reading.Amounts["CLMNursingCareHSS"]);
        Assert.Equal(528.65m, reading.Amounts["CLMServices"]);
        Assert.Equal(144.00m, reading.Amounts["CLMBoardAmt"]);
        Assert.Equal(13.50m, reading.Amounts["CLMInHosFees"]);
        Assert.Equal(435.00m, reading.Amounts["CLMProceduresFee"]);
        Assert.Equal(0.02m, reading.Amounts["CLMOthers1"]);
        Assert.Empty(reading.Problems);
        // A heading the rules do not name (IMAGING) and wrapped descriptions leave the section as it was; sub-totals are left out by their rule.
        Assert.Equal("DOCTOR CHARGES", reading.Lines.Single((l) => l.Text.StartsWith("RPT", StringComparison.Ordinal)).Section);
        Assert.Null(reading.Lines.Single((l) => l.Text.StartsWith("SUB TOTAL", StringComparison.Ordinal)).Field);
    }

    [Fact]
    public void A_line_whose_gross_less_discount_is_not_its_amount_is_flagged_and_a_cent_is_rounding()
    {
        Assert.Equal((8713.18m, (string?)null), BillReader.Net([9681.25m, 968.07m, 0m, 8713.18m], ["gross", "discount", "tax", "net"]));
        // OCR read 9,781.25 for 9,681.25. A cent either way is let through here: the lines must still add up to the total exactly.
        Assert.Contains("is 8,813.18", BillReader.Net([9781.25m, 968.07m, 0m, 8713.18m], ["gross", "discount", "tax", "net"]).Problem);
        Assert.Null(BillReader.Net([9681.26m, 968.07m, 0m, 8713.18m], ["gross", "discount", "tax", "net"]).Problem);
        // Pantai rounds each line: 157.50 less 4.73 printed as 152.78.
        Assert.Null(BillReader.Net([157.50m, 4.73m, 152.78m, 0m, 152.78m], ["gross", "discount", "other", "tax", "net"]).Problem);
        // Fewer amounts than columns: the last one is the amount.
        Assert.Equal(0.02m, BillReader.Net([0.02m], ["gross", "discount", "tax", "net"]).Net);
    }

    [Theory]
    [InlineData("LZZ00000042-1-NAME", "ZZ00000042")]
    [InlineData("LZZ00000044-1-NAME", "ZZ00000044")]
    [InlineData("LZZO0000044-1", "ZZ00000044")]
    [InlineData("no reference", null)]
    public void The_case_number_is_found_in_the_gl_reference(string glRef, string? caseNo) => Assert.Equal(caseNo, BillReader.CaseNo(glRef));

    [Theory]
    [InlineData("1,308.00", 1308.00)]
    [InlineData("(42.00)", -42.00)]
    [InlineData("-0.02", -0.02)]
    [InlineData("12-3527", null)]
    [InlineData("16/06/2026", null)]
    [InlineData("100%", null)]
    public void Amounts_are_read_as_printed(string token, double? expected) => Assert.Equal(expected is null ? null : (decimal)expected.Value, BillReader.Amount(token));

    [Fact]
    public void Printed_text_matches_a_rule_through_ocr_slips_but_not_a_different_line()
    {
        Assert.True(BillReader.Same(BillReader.Fold("TotaI ROOM CHARGES"), BillReader.Fold("Total ROOM CHARGES")));
        Assert.True(BillReader.Same(BillReader.Fold("MOLECULARLABORATORY"), BillReader.Fold("MOLECULAR LABORATORY")));
        Assert.False(BillReader.Same(BillReader.Fold("DRUGS FORMULARY II"), BillReader.Fold("DRUGS FORMULARY")));
        Assert.False(BillReader.Same(BillReader.Fold("IMAGING"), BillReader.Fold("PAGING")));
    }

    [Fact]
    public void Ocr_pieces_on_the_same_level_make_one_line_in_reading_order()
    {
        var page = new OcrPage(1, true, 1000, 100, [new("0.00", 600, 12, 50, 30), new("ROOM", 20, 10, 80, 30), new("144.00", 400, 14, 60, 30), new("NEXT", 20, 60, 80, 30)]);
        Assert.Equal(["ROOM 144.00 0.00", "NEXT"], BillReader.Lines(page).Select((l) => l.Text));
    }

    [Fact]
    public void Pages_without_the_marker_are_only_glanced_at_and_reading_stops_after_the_grand_total()
    {
        var ocr = new FakeOcr(
            Page(1, "LETTER OF GUARANTEE"),
            Page(2, "PATIENT BILL", "FORMAT : SUMMARY", "Total ROOM CHARGES|1.00|0.00|0.00|1.00"),
            Page(3, "FORMAT : SUMMARY", "GRAND TOTAL|1.00|0.00|0.00|1.00"),
            Page(4, "FORMAT : DETAIL BREAK-DOWN"),
            Page(5, "FORMAT : SUMMARY"));
        var progress = new List<(int, int)>();

        var document = BillPages.Read(ocr, [], SunwayRules(), (count, read) => progress.Add((count, read)));

        Assert.Equal(5, document.PageCount);
        Assert.Equal([(1, false), (2, true), (3, true)], document.Pages.Select((p) => (p.Page, p.Full)));
        Assert.Equal([(5, 1), (5, 2), (5, 3)], progress);
        // Without a marker every page is read in full.
        Assert.All(BillPages.Read(ocr, [], new BillRules()).Pages, (p) => Assert.True(p.Full));
    }

    private sealed class FakeOcr(params OcrPage[] pages) : IBillOcr
    {
        public int PageCount(byte[] file) => pages.Length;

        public OcrPage Read(byte[] file, int page, bool full)
        {
            var p = pages[page - 1];
            return full ? p : p with { Full = false, Regions = p.Regions.Where((r) => r.Y < p.Height / 3 || r.Y < 80).ToList() };
        }
    }

    [Fact]
    public void The_bill_is_checked_against_the_case_its_hospital_and_its_dates()
    {
        var reading = BillReader.Read(Document(Sunway), SunwayRules());
        var header = new InvoiceCaseHeader { CaseNo = "ZZ00000042", HospitalCode = "SUNWA", Hospital = "SUNWAY MEDICAL CENTRE", Admitted = new DateTime(2026, 6, 15), Discharged = new DateTime(2026, 6, 20) };
        var template = new BillTemplateRow { HospitalCode = "SUNWA", HospitalName = "SUNWAY MEDICAL CENTRE" };

        var checks = BillCaptureService.Checks(reading, header, template, 25849.43m, null).ToDictionary((c) => c.Name);

        Assert.True(checks["Case"].Ok);
        Assert.True(checks["Hospital"].Ok);
        Assert.True(checks["Admission date"].Ok);
        Assert.Equal((false, "Bill 21/06/2026, case 20/06/2026."), (checks["Discharge date"].Ok, checks["Discharge date"].Detail));
        Assert.True(checks["Lines add up to the bill's total"].Ok);
        Assert.True(checks["Invoice amount equals the bill's total"].Ok);
        Assert.Equal("No invoice of the case has this number: a new invoice will be added.", checks["Invoice"].Detail);

        var other = BillCaptureService.Checks(reading, header with { CaseNo = "ZZ00000001" }, template, 1m, new BillExistingInvoice(3, "SMC-IP 10000001", 25000m, true, "1", false))
            .ToDictionary((c) => c.Name);
        Assert.Equal("GL reference LZZ00000042-1 is for case ZZ00000042, not ZZ00000001.", other["Case"].Detail);
        Assert.False(other["Invoice amount equals the bill's total"].Ok);
        Assert.Equal((true, "Invoice SMC-IP 10000001 is in worksheet version 1: adjust that worksheet."), (other["Invoice"].Ok, other["Invoice"].Detail));
    }

    [Fact]
    public void A_template_needs_a_hospital_a_name_one_net_column_and_fields_the_invoice_has()
    {
        var validator = new BillTemplateRequestValidator();
        var request = new BillTemplateRequest();
        Assert.Equal("Please select the hospital.", validator.FirstError(request));
        request.HospitalCode = "SUNWA";
        Assert.Equal("Please enter the template name.", validator.FirstError(request));
        request.Name = "Sunway summary";
        Assert.Equal("Please enter the reading rules.", validator.FirstError(request));
        request.Rules = SunwayRules();
        Assert.Null(validator.FirstError(request));
        request.Rules.Columns = ["gross", "net", "net"];
        Assert.Equal("The amount columns must each be gross, discount, tax, net or other, with one net column.", validator.FirstError(request));
        request.Rules.Columns = ["gross", "discount", "tax", "net"];
        request.Rules.Lines.Add(new() { Text = "X", Field = "CLMTotalBoardAmt" });
        Assert.Equal("\"X\" goes to a field the invoice does not have.", validator.FirstError(request));
        request.Rules.Lines[^1] = new() { Kind = "page", Text = "X" };
        Assert.Equal("A rule is for a line or a section.", validator.FirstError(request));
    }

    [Fact]
    public void Rules_keep_their_shape_when_stored()
    {
        var rules = PantaiRules();
        var again = BillRules.FromJson(rules.ToJson());
        Assert.Equal(rules.ToJson(), again.ToJson());
        Assert.Equal(["gross", "discount", "tax", "net"], BillRules.FromJson(null).Columns);
    }

    [Fact]
    public void A_template_saved_before_its_rules_were_typed_is_not_finished()
    {
        Assert.Equal(["the Bill No label", "the Grand Total label", "a line or section rule that goes to an invoice field"], new BillRules().Missing());
        Assert.Empty(SunwayRules().Missing());
        Assert.Empty(PantaiRules().Missing());
        var leftOut = SunwayRules();
        leftOut.Lines = [new() { Text = "SUB TOTAL*" }];
        Assert.Equal(["a line or section rule that goes to an invoice field"], leftOut.Missing());
    }

    [Fact]
    public async Task A_file_that_is_not_a_bill_is_refused_before_anything_is_stored()
    {
        Assert.Equal("Please choose the bill to upload.", (await Assert.ThrowsAsync<Common.BusinessRuleException>(() => BillCaptureService.FileAsync(null))).Message);
        var text = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "file", "bill.docx");
        Assert.Equal("The bill must be a PDF or an image (JPG, PNG, TIFF or BMP).", (await Assert.ThrowsAsync<Common.BusinessRuleException>(() => BillCaptureService.FileAsync(text))).Message);
        var pdf = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "file", @"C:\scans\bill.PDF");
        Assert.Equal(("bill.PDF", 3), ((await BillCaptureService.FileAsync(pdf)).Name, (await BillCaptureService.FileAsync(pdf)).Data.Length));
    }
}

/// <summary>The procedures of Upload Bill and Bill Templates against the development database, in a transaction that is rolled back.</summary>
public class BillCaptureDatabaseTests
{
    [Fact]
    public async Task A_template_and_a_bill_are_stored_read_back_and_marked()
    {
        if (TestDb.MainDb is null) return;
        await SqlScripts.EnsureDeployedAsync(TestDb.MainDb);
        await using var session = await TestDb.Sessions().BeginAsync();
        var templates = new BillTemplateRepository();
        var captures = new BillCaptureRepository();
        var hospital = (await templates.HospitalsAsync(session)).First();
        var now = new DateTime(2026, 12, 6, 10, 0, 0);

        Assert.Equal(-1, await templates.SaveAsync(session, null, "NO-SUCH", "x", true, "{}", "TEST", now));
        var id = await templates.SaveAsync(session, null, hospital.Code, "Test template", true, new BillRules { PageMarker = "SUMMARY" }.ToJson(), "TEST", now);
        Assert.True(id > 0);
        Assert.Equal(id, (await templates.ForHospitalAsync(session, hospital.Code))!.TemplateId);
        Assert.Equal("SUMMARY", BillRules.FromJson((await templates.GetAsync(session, id))!.Rules).PageMarker);

        var sample = await captures.AddAsync(session, "S", null, id, "sample.pdf", [1, 2, 3], "TEST", now);
        var replaced = await captures.AddAsync(session, "S", null, id, "sample2.pdf", [4], "TEST", now);
        Assert.Null(await captures.GetAsync(session, sample));
        Assert.Equal((replaced, "sample2.pdf", "Q"), ((await templates.GetAsync(session, id))!.SampleCaptureId, (await templates.GetAsync(session, id))!.SampleName, (await templates.GetAsync(session, id))!.SampleStatus));

        var bill = await captures.AddAsync(session, "B", "ZZ99999999", id, "bill.pdf", [9, 9], "TEST", now);
        await captures.ProgressAsync(session, bill, 40, 7);
        await captures.FinishAsync(session, bill, "D", null, "{\"pageCount\":40,\"pages\":[]}", now);
        var row = (await captures.GetAsync(session, bill))!;
        Assert.Equal(("ZZ99999999", "D", 40, 7, 40), (row.CaseNo, row.Status, row.PageCount, row.PagesRead, BillReadingWorker.Document(row.Ocr)!.PageCount));
        Assert.Equal(bill, (await captures.ListForCaseAsync(session, "ZZ99999999")).Single().CaptureId);
        Assert.Equal(0, await captures.SetInvoiceAsync(session, bill, "ZZ99999999", 12));
        Assert.Equal(1, await captures.SetInvoiceAsync(session, bill, "ZZ00000000", 12));
        Assert.Equal(12, (await captures.GetAsync(session, bill))!.InvoiceIndex);
        Assert.Equal(0, await captures.RequeueAsync(session, bill));
        Assert.Equal(("Q", (string?)null), ((await captures.GetAsync(session, bill))!.Status, (await captures.GetAsync(session, bill))!.Ocr));

        // A bill uploaded by mistake can go; one an invoice was saved from stays while the invoice is there; a sample goes only with its template.
        var invoice = await session.Connection.ExecuteScalarAsync<int?>("SELECT MAX(INVIndex) FROM genisis.WS_ClaimInvoice", transaction: session.Transaction);
        if (invoice is { } saved)
        {
            Assert.Equal(0, await captures.SetInvoiceAsync(session, bill, "ZZ99999999", saved));
            Assert.Equal(2, await captures.DeleteAsync(session, bill));
            Assert.NotNull(await captures.GetAsync(session, bill));
            Assert.Equal(0, await captures.SetInvoiceAsync(session, bill, "ZZ99999999", -1));
        }
        Assert.Equal(0, await captures.DeleteAsync(session, bill));
        Assert.Null(await captures.GetAsync(session, bill));
        Assert.Equal(1, await captures.DeleteAsync(session, bill));
        Assert.Equal(1, await captures.DeleteAsync(session, replaced));

        Assert.Equal(0, await templates.DeleteAsync(session, id));
        Assert.Null(await captures.GetAsync(session, replaced));
        Assert.Equal(1, await templates.DeleteAsync(session, id));
    }
}

/// <summary>
/// The sample bills of the hospitals read by the real OCR engine, when GENISIS_TEST_BILLS names the folder that holds them (the bills are patients' data: they are not kept with the code).
/// Slow: several minutes.
/// </summary>
public class BillOcrSampleTests
{
    private static readonly string? Folder = Environment.GetEnvironmentVariable("GENISIS_TEST_BILLS");

    /// <summary>
    /// expected.txt in the folder lists the bills, one a line: file|layout (sunway or pantai)|case|bill no|bill total. The real numbers stay with the bills, not with the code.
    /// </summary>
    [Fact]
    public void Each_sample_bill_is_read_and_its_lines_add_up()
    {
        var list = Folder is null ? null : Path.Combine(Folder, "expected.txt");
        if (list is null || !File.Exists(list)) return;
        using var ocr = new PaddleBillOcr();
        foreach (var line in File.ReadAllLines(list).Where((l) => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#')))
        {
            var (file, layout, caseNo, billNo, total) = line.Split('|') is [var f, var l, var c, var b, var t] ? (f, l, c, b, decimal.Parse(t, System.Globalization.CultureInfo.InvariantCulture)) : throw new FormatException(line);
            var rules = layout == "sunway" ? BillSampleTemplates.Sunway() : BillSampleTemplates.Pantai();

            var reading = BillReader.Read(BillPages.Read(ocr, File.ReadAllBytes(Path.Combine(Folder!, file)), rules), rules);

            // OCR may drop the space in "SMC-IP 10000002": numbers are compared without spaces, as an invoice of the case is found by its number.
            Assert.Equal((file, caseNo, BillReader.Key(billNo), total), (file, reading.Header.CaseNo, BillReader.Key(reading.Header.BillNo), reading.Header.GrandTotal));
            Assert.Equal((file, total), (file, reading.LinesTotal));
            Assert.Empty(reading.Problems);
        }
    }
}

/// <summary>The templates of the two layouts of the sample bills, as a user would set them up.</summary>
internal static class BillSampleTemplates
{
    public static BillRules Sunway() => new()
    {
        PageMarker = "FORMAT : SUMMARY",
        Header = new() { BillNo = "BILL NO", BillDate = "BILL DATE", GlRef = "GL REFERENCE NO", Admitted = "ADMISSION DATE", Discharged = "DISCHARGE DATE", GrandTotal = "GRAND TOTAL" },
        Lines =
        [
            new() { Text = "Total ROOM CHARGES", Field = "CLMBoardAmt" },
            new() { Text = "Total HOSPITAL MEDICAL SERVICES", Field = "CLMServices" },
            new() { Text = "Total CONSULTANT(S) FEES", Field = "CLMInHosFees" },
        ],
    };

    public static BillRules Pantai() => new()
    {
        PageMarker = "INPATIENT BILL - SUMMARY",
        Columns = ["gross", "discount", "other", "tax", "net"],
        Header = new() { BillNo = "Bill No", BillDate = "Bill Date / Time", GlRef = "GL No", Admitted = "Adm Date / Time", Discharged = "Dis Date / Time", GrandTotal = "TOTAL BILL AMOUNT" },
        Lines =
        [
            new() { Text = "MEDICATION", Field = "CLMPharmacyHSS" },
            new() { Text = "MEDICAL & SURGICAL", Field = "CLMMedSuppliesHSS" },
            new() { Text = "NURSING PROCEDURE", Field = "CLMNursingSvrHSS" },
            new() { Text = "IMAGING", Field = "CLMRadiologiHSS" },
            new() { Text = "NURSING CARE", Field = "CLMNursingCareHSS" },
            new() { Text = "LABORATORY", Field = "CLMLabHSS" },
            new() { Text = "ADMINISTRATIVE", Field = "CLMAdmin" },
            new() { Text = "GASES SUPPLY", Field = "CLMMiscHSS" },
            new() { Text = "MISCELLANEOUS", Field = "CLMMiscHSS" },
            new() { Text = "ROOM AND BOARD", Field = "CLMBoardAmt" },
            new() { Text = "MEDICAL OFFICER", Field = "CLMInHosFees" },
            new() { Text = "EQUIPMENT /", Field = "CLMEquipHSS" },
            new() { Text = "SUB TOTAL:", Field = "" },
            new() { Text = "GRAND TOTAL:", Field = "" },
            new() { Text = "ROUNDING ADJUSTMENT", Field = "CLMOthers1" },
            new() { Kind = "section", Text = "DOCTOR CHARGES", Field = "CLMInHosFees" },
            new() { Kind = "section", Text = "PROCEDURE", Field = "CLMProceduresFee" },
            new() { Kind = "section", Text = "CONSULTATION & ASSESSMENT", Field = "CLMInHosWard" },
        ],
    };
}
