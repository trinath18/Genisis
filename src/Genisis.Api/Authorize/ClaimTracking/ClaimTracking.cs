using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Genisis.Api.Authorize.Dcu;
using Genisis.Api.Common;
using Genisis.Api.Data;
using Genisis.Api.Finance;

namespace Genisis.Api.Authorize.ClaimTracking;

/// <summary>What a value of a criterion is: a code (a few letters), a text, a date, a whole number or an "empty" tick.</summary>
public enum CriterionKind
{
    Code,
    Text,
    Date,
    Number,
    Flag,
    Amount,
}

/// <summary>
/// The boxes of the Selection Criteria panels of the Claim Report forms, by the name the request and genisis.ClaimTrack_Where use. A field of a form (the id the catalog lists) stands for its box, its range
/// (<c>xFrom</c>, <c>xTo</c>) and its "empty" tick (<c>blankX</c>), whichever of them exist.
/// </summary>
public static class ClaimTrackingCriteria
{
    private static readonly string[] Codes =
    [
        "healthType", "insType", "dataStatus", "policyStatus", "expired", "payor", "stayType", "cashType", "payTo", "memberType", "supplementaryType", "claimability", "casePending", "claimPending",
        "race", "sex", "relation", "takeOver", "branch", "proCat", "clmCashType", "claimPendingCode", "renewal", "clmClaimability",
    ];
    private static readonly string[] Texts = ["groupCompany", "hospital", "hospitalGroup", "agentCode", "policyNo", "doctor", "patientName", "state"];
    private static readonly string[] Numbers = ["caseStatus", "policyStatusGroup", "stayGroup", "clmStayGroup", "doaYear", "dodYear"];
    private static readonly string[] TextRanges = ["firstDiag", "finalDiag", "repCat", "repCode", "claimNature", "plan", "caseNo", "memberNo", "bordxNo", "ageband", "icNo", "mbmIc", "policyRange", "polYear", "version"];
    private static readonly string[] DateRanges = ["doa", "dod", "dor", "payorEff", "payorExp", "join", "dob", "bordxDate", "dow"];
    private static readonly string[] DayRanges = ["dayInsured", "doaEff", "dorDoa", "expDoa", "dpoDod", "bordxDod", "invDor", "invDod", "preDoa", "folDod", "noOfDay"];
    private static readonly string[] AmountRanges = ["actual", "approved"];
    private static readonly string[] Blanks =
    [
        "healthType", "insType", "memberType", "dataStatus", "claimability", "policyStatus", "caseStatus", "pending", "expired", "agentCode", "policyNo", "payor", "groupCompany", "hospital", "hospitalGroup",
        "doctor", "doa", "dod", "dor", "firstDiag", "finalDiag", "repCode", "repCat", "plan", "payorEff", "payorExp", "join", "dob", "claimNature", "bordxNo", "bordxDate", "payTo", "dayInsured", "doaEff",
        "dorDoa", "expDoa", "dpoDod", "bordxDod", "invDor", "invDod", "preDoa", "folDod",
        "race", "sex", "relation", "state", "renewal", "takeOver", "polYear", "icNo", "dow", "policyStatusGroup",
    ];

    /// <summary>Every criterion the where function reads, with its kind.</summary>
    public static readonly IReadOnlyDictionary<string, CriterionKind> Kinds = Build();

    private static Dictionary<string, CriterionKind> Build()
    {
        var kinds = new Dictionary<string, CriterionKind>(StringComparer.Ordinal);
        foreach (var k in Codes) kinds[k] = CriterionKind.Code;
        foreach (var k in Texts) kinds[k] = CriterionKind.Text;
        foreach (var k in TextRanges) (kinds[k + "From"], kinds[k + "To"]) = (CriterionKind.Text, CriterionKind.Text);
        foreach (var k in DateRanges) (kinds[k + "From"], kinds[k + "To"]) = (CriterionKind.Date, CriterionKind.Date);
        foreach (var k in DayRanges) (kinds[k + "From"], kinds[k + "To"]) = (CriterionKind.Number, CriterionKind.Number);
        foreach (var k in AmountRanges) (kinds[k + "From"], kinds[k + "To"]) = (CriterionKind.Amount, CriterionKind.Amount);
        foreach (var k in Blanks) kinds["blank" + char.ToUpperInvariant(k[0]) + k[1..]] = CriterionKind.Flag;
        foreach (var k in Numbers) kinds[k] = CriterionKind.Number;
        return kinds;
    }

    /// <summary>The request names a field of a form stands for.</summary>
    public static IEnumerable<string> KeysOf(string field)
    {
        var names = field switch
        {
            "memberType" => ["memberType", "supplementaryType", "blankMemberType"],
            "pending" => ["casePending", "blankPending"],
            _ => new[] { field, field + "From", field + "To", "blank" + char.ToUpperInvariant(field[0]) + field[1..] },
        };
        return names.Where(Kinds.ContainsKey);
    }

    /// <summary>
    /// The criteria a report reads, as the XML document of genisis.ClaimTrack_Where: only the names of the report's fields, each checked for its kind (a bad value is a <see cref="BusinessRuleException"/>);
    /// blank values and unticked boxes are left out.
    /// </summary>
    public static string Xml(IReadOnlyDictionary<string, string?>? values, IEnumerable<string> fields)
    {
        var root = new XElement("c");
        if (values is null) return root.ToString(SaveOptions.DisableFormatting);
        foreach (var key in fields.SelectMany(KeysOf).Distinct())
        {
            if (!values.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw)) continue;
            var value = raw.Trim();
            var text = Kinds[key] switch
            {
                CriterionKind.Flag => value.Equals("true", StringComparison.OrdinalIgnoreCase) ? "true" : null,
                CriterionKind.Date => DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                    ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : throw new BusinessRuleException($"{Label(key)} is not a valid date."),
                CriterionKind.Number => int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)
                    ? n.ToString(CultureInfo.InvariantCulture)
                    : throw new BusinessRuleException($"{Label(key)} must be a whole number."),
                CriterionKind.Amount => decimal.TryParse(value.Replace(",", ""), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var a) && Math.Abs(a) < 1_000_000_000_000m
                    ? a.ToString(CultureInfo.InvariantCulture)
                    : throw new BusinessRuleException($"{Label(key)} must be an amount."),
                CriterionKind.Code => value.Length <= 10 && value.All(char.IsLetterOrDigit) ? value : throw new BusinessRuleException($"Select a valid {Label(key)}."),
                _ => value.Length <= 200 ? Clean(value) : throw new BusinessRuleException($"{Label(key)} is too long."),
            };
            if (text is not null) root.Add(new XElement(key, text));
        }

        return root.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>A criterion's name for a message (planFrom: plan).</summary>
    private static string Label(string key) => key.EndsWith("From", StringComparison.Ordinal) ? key[..^4] : key.EndsWith("To", StringComparison.Ordinal) ? key[..^2] : key;

    /// <summary>Removes the characters XML cannot hold.</summary>
    private static string Clean(string value)
    {
        var text = new StringBuilder(value.Length);
        foreach (var ch in value)
            if (ch is '\t' or '\n' or '\r' || (ch >= 0x20 && !char.IsSurrogate(ch) && ch != 0xFFFE && ch != 0xFFFF)) text.Append(ch);
        return text.ToString();
    }
}

/// <summary>One list of a Claim Report form: a report type and selection, the case of genisis.ClaimTrack_Run that gives its rows and its columns.</summary>
public sealed class ClaimTrackingReport
{
    /// <summary>Index of the report type (cboReportType).</summary>
    public int TypeIndex { get; set; }

    /// <summary>The report type.</summary>
    public string Type { get; set; } = "";

    /// <summary>Index of the selection (cboReportSelection); null for a type with none.</summary>
    public int? SelectionIndex { get; set; }

    /// <summary>The selection.</summary>
    public string? Selection { get; set; }

    /// <summary>The desktop routine that filled the list (for the migration notes).</summary>
    public string Routine { get; set; } = "";

    /// <summary>Claim Report 1: claim or case (cboClaimCase); none for the other forms.</summary>
    public string? Mode { get; set; }

    /// <summary>The case of the form's legacy procedure (Claim Report 1: its key in genisis.ClaimReport1_Run, such as 92r).</summary>
    [JsonConverter(typeof(CaseKeyConverter))]
    public string Case { get; set; } = "";

    /// <summary>Case reports of Claim Report 1: the case that gives the duration of stay of each group (DurationStay).</summary>
    public string? DurationCase { get; set; }

    /// <summary>The fields that tell a group of the duration case from another.</summary>
    public List<string> DurationKeys { get; set; } = [];

    /// <summary>A list the desktop filled its own way: durationBands, dailyPivot, monthPivot or reminder.</summary>
    public string? Engine { get; set; }

    /// <summary>dailyPivot, monthPivot: the case that gives the days (months) of each payor and the field that holds the day (month).</summary>
    public string? PivotCase { get; set; }

    /// <summary>The field of <see cref="PivotCase"/> that holds the day or month.</summary>
    public string? PivotField { get; set; }

    /// <summary>What the desktop checked before searching: sameMonthDoa, sameMonthDod, sameDayDod or year.</summary>
    public string? Check { get; set; }

    /// <summary>Fields this list has besides the form's own (the boxes the desktop applied to it only).</summary>
    public List<string> AddCriteria { get; set; } = [];

    /// <summary>Fields of the form this list does not have (the box the desktop disabled for it).</summary>
    public List<string> DropCriteria { get; set; } = [];

    /// <summary>CLM Value Control: the cells are worked out by <see cref="ClaimTrackingEngine.ValueControl"/>.</summary>
    public bool ValueControl { get; set; }

    /// <summary>The columns, in the desktop's order (the DCU report's kinds of column).</summary>
    public List<DcuColumnDefinition> Columns { get; set; } = [];
}

/// <summary>A case key written as a number (Claim Report 3, 4) or a text (Claim Report 1).</summary>
public sealed class CaseKeyConverter : JsonConverter<string>
{
    /// <inheritdoc />
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Number ? reader.GetInt32().ToString(CultureInfo.InvariantCulture) : reader.GetString() ?? "";

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}

/// <summary>A Claim Report form: its title, the fields of its Selection Criteria panel (in the desktop's order) and its lists.</summary>
public sealed class ClaimTrackingForm
{
    /// <summary>1 to 4.</summary>
    public int Form { get; set; }

    /// <summary>The menu caption.</summary>
    public string Title { get; set; } = "";

    /// <summary>The legacy form (and its Jupiter copy).</summary>
    public string Legacy { get; set; } = "";

    /// <summary>Claim Report 1: claim and case (the lists of each are its own); none for the other forms.</summary>
    public List<string>? Modes { get; set; }

    /// <summary>The fields of the panel.</summary>
    public List<string> Criteria { get; set; } = [];

    /// <summary>The lists.</summary>
    public List<ClaimTrackingReport> Reports { get; set; } = [];

    /// <summary>The list of a report type and selection (no selection is the type's first; a type without selections ignores it); null when there is none.</summary>
    public ClaimTrackingReport? Find(int type, int? selection, string? mode = null)
    {
        if (Modes is { Count: > 0 } && (mode is null || !Modes.Contains(mode))) return null;
        var ofType = Reports.Where(r => r.TypeIndex == type && (Modes is not { Count: > 0 } || r.Mode == mode)).ToList();
        if (ofType.Count == 0) return null;
        if (ofType.All(r => r.SelectionIndex is null)) return ofType[0];
        return ofType.FirstOrDefault(r => r.SelectionIndex == (selection ?? ofType.Min(x => x.SelectionIndex)));
    }

    /// <summary>The fields a list reads.</summary>
    public List<string> FieldsOf(ClaimTrackingReport report) => Criteria.Concat(report.AddCriteria).Where(f => !report.DropCriteria.Contains(f)).Distinct().ToList();
}

/// <summary>The Claim Report forms, read from the catalog written from the desktop's routines.</summary>
public sealed class ClaimTrackingCatalog
{
    private static readonly Lazy<ClaimTrackingCatalog> Shared = new(Load);

    /// <summary>The catalog (read once).</summary>
    public static ClaimTrackingCatalog Instance => Shared.Value;

    /// <summary>Every form.</summary>
    public IReadOnlyList<ClaimTrackingForm> Forms { get; }

    /// <summary>Wraps the forms.</summary>
    public ClaimTrackingCatalog(IReadOnlyList<ClaimTrackingForm> forms) => Forms = forms;

    /// <summary>A form; null when there is none.</summary>
    public ClaimTrackingForm? Form(int form) => Forms.FirstOrDefault(f => f.Form == form);

    private static ClaimTrackingCatalog Load()
    {
        using var stream = typeof(ClaimTrackingCatalog).Assembly.GetManifestResourceStream("Genisis.Api.Authorize.ClaimTracking.ClaimTrackingCatalog.json")
            ?? throw new InvalidOperationException("The claim tracking catalog is not embedded in the assembly.");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        return new ClaimTrackingCatalog(JsonSerializer.Deserialize<List<ClaimTrackingForm>>(stream, options) ?? []);
    }
}

/// <summary>The cells the catalog's columns cannot describe.</summary>
public static class ClaimTrackingEngine
{
    private const string Plain = "#,##0.00";

    /// <summary>The column headings of CLM Value Control (ListViewHeader2).</summary>
    public static readonly string[] ValueControlHeaders =
        ["Claim No", "Date", "HospInvAmt", "HospExcess", "HospColExcess", "Pay2Hosp", "MemInvActual", "FinalTotActual", "HospAppr", "MemAppr", "TotAppr", "HospAmtChk", "TotActualChk", "MemAmtChk", "TotActualChk"];

    /// <summary>
    /// ClaimValueListing: a claim's hospital invoice (when it is paid to the hospital), what the member paid, what is payable and the checks of one against the other. The desktop kept the hospital
    /// invoice of the last hospital-paid row in the checks of a member-paid row and compared the approved total with an undeclared variable (always 0); here a member-paid row has no hospital invoice
    /// and the last check is the approved total less the final actual total.
    /// </summary>
    public static List<string[]> ValueControl(IEnumerable<DcuRow> rows) =>
        rows.Select(row =>
        {
            var toHospital = string.Equals(row.Text("INVPayTo")?.Trim(), "H", StringComparison.OrdinalIgnoreCase);
            var hospInv = toHospital ? row.Number("INVAmount") ?? 0m : 0m;
            var excess = row.Number("CLMExcess") ?? 0m;
            var colExcess = row.Number("INVPaidByMem") ?? 0m;
            var payHosp = row.Number("CLMPayableByMedix2H") ?? 0m;
            var memActual = row.Number("CLMReimburse") ?? 0m;
            var finalActual = row.Number("CLMTotalActual") ?? 0m;
            var total = payHosp + memActual;
            string M(decimal v) => v.ToString(Plain, CultureInfo.InvariantCulture);
            string[] cells =
            [
                $"{row.Text("CASNumber")}-{row.Text("ClaimVersion")}",
                row["ClaimCloseDate"] is DateTime d ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "",
                toHospital ? M(hospInv) : "",
                M(excess), M(colExcess), M(payHosp), M(memActual), M(finalActual), M(payHosp), M(memActual), M(total),
                M(hospInv - colExcess - payHosp), M(hospInv + memActual - finalActual), M(0m), M(total - finalActual),
            ];
            return cells;
        }).ToList();

    private static string Money(decimal v) => v.ToString(Plain, CultureInfo.InvariantCulture);

    private static string Abs(decimal? v) => Money(Math.Abs(v ?? 0m));

    /// <summary>The checks of SearchRecords before the admission and discharge lists: a month list needs both dates in one month, the daily discharge list one date, a YTD list the year.</summary>
    public static void Check(ClaimTrackingReport report, IReadOnlyDictionary<string, string?>? values)
    {
        string? V(string k) => values is not null && values.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
        switch (report.Check)
        {
            case "sameMonthDoa" or "sameMonthDod":
            {
                var (from, to) = report.Check == "sameMonthDoa" ? (V("doaFrom"), V("doaTo")) : (V("dodFrom"), V("dodTo"));
                if (from is null || to is null) throw new BusinessRuleException(report.Check == "sameMonthDoa" ? "Date of Admitted can't be empty" : "Date of Discharge can't be empty");
                if (from.Length < 7 || to.Length < 7 || from[..7] != to[..7]) throw new BusinessRuleException("Must key in same Month");
                break;
            }
            case "sameDayDod":
                if (V("dodFrom") is null || V("dodTo") is null) throw new BusinessRuleException("Date of Discharge can't be empty");
                if (V("dodFrom") != V("dodTo")) throw new BusinessRuleException("Must key in same Date of Discharge");
                break;
            case "year":
                if (V("doaYear") is null && V("dodYear") is null) throw new BusinessRuleException("Please enter Year");
                break;
        }
    }

    /// <summary>DurationCashless, DurationReimbursement: the claims, the approved amount and the BTBG amount by the days from discharge to the payor's payment (under 14, 14 to 30, 31 to 60, over 60).</summary>
    public static List<string[]> DurationBands(IEnumerable<DcuRow> rows)
    {
        string[] labels = ["< 14 days", "14 - 30 days", "31 - 60 days", "More than 60 days"];
        var claims = new decimal?[4];
        var approved = new decimal?[4];
        var btbg = new decimal?[4];
        foreach (var row in rows)
        {
            if (row.Number("Duration") is not { } d) continue;
            var i = d <= 14 ? 0 : d <= 30 ? 1 : d <= 60 ? 2 : 3;
            claims[i] = (claims[i] ?? 0m) + (row.Number("TotalClaims") ?? 0m);
            approved[i] = (approved[i] ?? 0m) + (row.Number("TotalApproved") ?? 0m);
            btbg[i] = (btbg[i] ?? 0m) + (row.Number("CLMBTBGAmt") ?? 0m);
        }

        if (claims.All(c => c is null)) return [];
        return labels.Select((l, i) => new[]
        {
            l, claims[i]?.ToString("0", CultureInfo.InvariantCulture) ?? "", approved[i] is { } a ? Money(a) : "", "", btbg[i] is { } b ? Money(b) : "",
        }).ToList();
    }

    /// <summary>
    /// MonthyReportListing: one row per payor (the payors of the list, without the empty one), then each day it has in the month (in order) as "dd/mm/yyyy-Weekday" and its count, and the BTBG amount.
    /// The desktop kept at most 31 days.
    /// </summary>
    public static List<string[]> DailyPivot(IEnumerable<DcuRow> payors, IEnumerable<DcuRow> days, string dayField)
    {
        var byPayor = days.GroupBy(r => r.Text("PAYCode")?.Trim() ?? "").ToDictionary(g => g.Key, g => g.Where(r => r[dayField] is DateTime).OrderBy(r => (DateTime)r[dayField]!).ToList());
        var result = new List<string[]>();
        foreach (var payor in payors)
        {
            if (payor.Text("PAYCode")?.Trim() is not { Length: > 0 } code) continue;
            var cells = new string[64];
            Array.Fill(cells, "");
            cells[0] = payor.Text("PAYCode")!;
            var list = byPayor.GetValueOrDefault(code) ?? [];
            for (var i = 0; i < list.Count && i < 31; i++)
            {
                var date = (DateTime)list[i][dayField]!;
                cells[1 + i * 2] = date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + "-" + date.DayOfWeek;
                cells[2 + i * 2] = list[i].Text("Total") ?? "";
            }

            cells[63] = Abs(payor.Number("CLMBTBGAmt"));
            result.Add(cells);
        }

        return result;
    }

    /// <summary>YearListing: one row per payor (without the empty one), its cases in each month of the year and the BTBG amount.</summary>
    public static List<string[]> MonthPivot(IEnumerable<DcuRow> payors, IEnumerable<DcuRow> months)
    {
        var byPayor = months.GroupBy(r => r.Text("PAYCode")?.Trim() ?? "").ToDictionary(g => g.Key, g => g.ToList());
        var result = new List<string[]>();
        foreach (var payor in payors)
        {
            if (payor.Text("PAYCode")?.Trim() is not { Length: > 0 } code) continue;
            var cells = new string[14];
            Array.Fill(cells, "");
            cells[0] = payor.Text("PAYCode")!;
            foreach (var m in byPayor.GetValueOrDefault(code) ?? [])
                if (m.Number("Month") is { } month && month is >= 1 and <= 12) cells[(int)month] = m.Text("TotalCases") ?? "";
            cells[13] = Abs(payor.Number("CLMBTBGAmt"));
            result.Add(cells);
        }

        return result;
    }

    /// <summary>ReminderListing: one row per case and reminder version, its first four reminder dates (by reminder number 0 to 3) side by side; a bordx status that is empty shows "Null".</summary>
    public static List<string[]> Reminders(IEnumerable<DcuRow> rows)
    {
        string D(DcuRow r, string f) => r[f] is DateTime d ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : r.Text(f) ?? "";
        var result = new List<string[]>();
        string[]? current = null;
        string? key = null;
        foreach (var row in rows)
        {
            var k = $"{row.Text("CASNumber")}\u001f{row.Text("REMVersion")}";
            if (current is null || k != key)
            {
                current = [row.Text("CASNumber") ?? "", row.Text("CASStatus") ?? "", D(row, "CASTokenDate"), D(row, "CASDPOC"), row.Text("CASClaimability") ?? "", row.Text("CASPAYType") ?? "",
                    row.Text("BordxStatus") ?? "Null", row.Text("CASPending") ?? "", "", "", "", "", ""];
                result.Add(current);
                key = k;
            }

            if (row.Number("REMNumber") is { } n && n is >= 0 and <= 3) current[8 + (int)n] = D(row, "REMDate");
            current[12] = Abs(row.Number("CLMBTBGAmt"));
        }

        return result;
    }
}

/// <summary>The request of a list: the report type and selection, and the criteria by name (a tick is "true").</summary>
public class ClaimTrackingRequest
{
    /// <summary>Claim Report 1: claim or case.</summary>
    public string? Mode { get; set; }

    /// <summary>Index of the report type.</summary>
    public int ReportType { get; set; }

    /// <summary>Index of the selection; none for a type with none.</summary>
    public int? Selection { get; set; }

    /// <summary>The criteria.</summary>
    public Dictionary<string, string?>? Criteria { get; set; }
}

/// <summary>A selection of a report type, with the fields its list reads.</summary>
public record ClaimTrackingSelection(int Index, string Name, List<string> Criteria);

/// <summary>A report type with its selections (a type with none has one, unnamed).</summary>
public record ClaimTrackingType(int Index, string Name, List<ClaimTrackingSelection> Selections, string? Mode = null);

/// <summary>A form's lists and the lists of its panel.</summary>
public record ClaimTrackingLookups(
    int Form, string Title, List<string>? Modes, List<ClaimTrackingType> ReportTypes, List<DcuCode> InsTypes, List<DcuPayor> Payors, List<DcuCode> PolicyStatuses, List<string> Hospitals,
    List<string> HospitalGroups, List<string> States, List<DcuCode> ProductCategories);

/// <summary>The lists of the panels the server reads (genisis.ClaimTrack_Lookups).</summary>
public record ClaimTrackingLists(List<string> Hospitals, List<string> HospitalGroups, List<string> States, List<DcuCode> ProductCategories);

/// <summary>Runs the Claim Report queries.</summary>
public interface IClaimTrackingRepository
{
    /// <summary>The hospitals, hospital groups, states and product categories.</summary>
    Task<ClaimTrackingLists> LookupsAsync(IDbSession session);

    /// <summary>One case of a form, at most <paramref name="max"/> rows.</summary>
    Task<List<DcuRow>> RunAsync(IDbSession session, int form, string caseKey, string criteriaXml, int max);
}

/// <inheritdoc />
public sealed class ClaimTrackingRepository : IClaimTrackingRepository
{
    /// <summary>The desktop gave each query 300 seconds.</summary>
    private const int Timeout = 300;

    /// <inheritdoc />
    public async Task<ClaimTrackingLists> LookupsAsync(IDbSession session)
    {
        using var grid = await session.Connection.ProcMultipleAsync("genisis.ClaimTrack_Lookups", null, session.Transaction);
        return new ClaimTrackingLists(
            (await grid.ReadAsync<string>()).ToList(), (await grid.ReadAsync<string>()).ToList(), (await grid.ReadAsync<string>()).ToList(), (await grid.ReadAsync<DcuCode>()).ToList());
    }

    /// <inheritdoc />
    public async Task<List<DcuRow>> RunAsync(IDbSession session, int form, string caseKey, string criteriaXml, int max)
    {
        var rows = form == 1
            ? await Dapper.SqlMapper.QueryAsync(session.Connection, "genisis.ClaimReport1_Run", new { @case = caseKey, criteria = criteriaXml, max }, session.Transaction, Timeout, System.Data.CommandType.StoredProcedure)
            : await Dapper.SqlMapper.QueryAsync(
                session.Connection, "genisis.ClaimTrack_Run", new { form, @case = int.Parse(caseKey, CultureInfo.InvariantCulture), criteria = criteriaXml, max }, session.Transaction, Timeout, System.Data.CommandType.StoredProcedure);
        return rows.Select(r => new DcuRow((IDictionary<string, object?>)r)).ToList();
    }
}

/// <summary>Authorize Claims > Claim Tracking > Claim Report 1 to 4 (legacy FrmClaimRpt .. FrmClaimRpt4 and the Jupiter copies).</summary>
public class ClaimTrackingService(IDbSessions sessions, IClaimTrackingRepository repository, IDcuReportRepository dcu, ILogger<ClaimTrackingService> log)
{
    /// <summary>The form, or a <see cref="NotFoundException"/>.</summary>
    public static ClaimTrackingForm FormOf(int form) => ClaimTrackingCatalog.Instance.Form(form) ?? throw new NotFoundException("There is no such claim report.");

    /// <summary>ComboListing: the report types with their selections and fields (by claim and case for Claim Report 1), and the lists of the panel.</summary>
    public async Task<ClaimTrackingLookups> LookupsAsync(int form)
    {
        var f = FormOf(form);
        await using var session = await sessions.OpenAsync();
        var (ins, payors, statuses) = await dcu.LookupsAsync(session);
        var lists = await repository.LookupsAsync(session);
        var types = f.Reports.GroupBy(r => (r.Mode, r.TypeIndex)).OrderBy(g => g.Key.Mode).ThenBy(g => g.Key.TypeIndex)
            .Select(g => new ClaimTrackingType(
                g.Key.TypeIndex, g.First().Type, g.OrderBy(r => r.SelectionIndex).Select(r => new ClaimTrackingSelection(r.SelectionIndex ?? 0, r.Selection ?? "", f.FieldsOf(r))).ToList(), g.Key.Mode))
            .ToList();
        return new ClaimTrackingLookups(f.Form, f.Title, f.Modes, types, ins, payors, statuses, lists.Hospitals, lists.HospitalGroups, lists.States, lists.ProductCategories);
    }

    /// <summary>cboPayorCode_Click: the group companies of a payor.</summary>
    public async Task<List<string>> GroupCompaniesAsync(string? payor)
    {
        if (string.IsNullOrWhiteSpace(payor)) return [];
        await using var session = await sessions.OpenAsync();
        return await dcu.GroupCompaniesAsync(session, payor.Trim());
    }

    /// <summary>cmdSearch_Click: the list asked for, once for the whole list (the ICD descriptions and durations too); nothing found is "No record found!", more than 5,000 rows are cut and said so.</summary>
    public async Task<DcuReportResult> RunAsync(int form, ClaimTrackingRequest request, string userCode)
    {
        var f = FormOf(form);
        var mode = request.Mode?.Trim().ToLowerInvariant();
        var report = f.Find(request.ReportType, request.Selection, mode) ?? throw new BusinessRuleException(f.Modes is { Count: > 0 } && mode is null ? "Please select Claim or Case." : "Please select a Report Type.");
        ClaimTrackingEngine.Check(report, request.Criteria);
        var criteria = ClaimTrackingCriteria.Xml(request.Criteria, f.FieldsOf(report));
        await using var session = await sessions.OpenAsync();
        var data = await repository.RunAsync(session, f.Form, report.Case, criteria, FinanceLimits.FetchRows);
        var truncated = data.Count > FinanceLimits.MaxRows;
        if (truncated) data = data.Take(FinanceLimits.MaxRows).ToList();

        List<string[]> rows;
        var columns = report.Columns.Select(c => new DcuResultColumn(c.Header, c.Right)).ToList();
        if (report.ValueControl)
        {
            rows = ClaimTrackingEngine.ValueControl(data);
            columns = ClaimTrackingEngine.ValueControlHeaders.Select((h, i) => new DcuResultColumn(h, i >= 2)).ToList();
        }
        else if (report.Engine == "durationBands") rows = ClaimTrackingEngine.DurationBands(data);
        else if (report.Engine == "reminder") rows = ClaimTrackingEngine.Reminders(data);
        else if (report.Engine is "dailyPivot" or "monthPivot")
        {
            var days = await repository.RunAsync(session, f.Form, report.PivotCase!, criteria, int.MaxValue);
            rows = report.Engine == "dailyPivot" ? ClaimTrackingEngine.DailyPivot(data, days, report.PivotField!) : ClaimTrackingEngine.MonthPivot(data, days);
        }
        else
        {
            var definition = new DcuReportDefinition { Columns = report.Columns, DurationKeys = report.DurationKeys };
            var durations = new Dictionary<string, decimal>();
            if (report.DurationCase is { } durationCase)
            {
                // the duration case is read by the group keys; the definition's DurationCase only says the duration is the group's
                definition.DurationCase = 0;
                durations = DcuReportEngine.SumDurations(await repository.RunAsync(session, f.Form, durationCase, criteria, int.MaxValue), report.DurationKeys);
            }

            var icd = await dcu.IcdDescriptionsAsync(session, DcuReportEngine.IcdCodes(definition, data));
            var bordx = await dcu.CaseBordxAsync(session, DcuReportEngine.CaseNumbers(definition, data));
            rows = DcuReportEngine.Build(definition, data, new DcuLookupData(durations, icd, bordx));
        }

        if (rows.Count == 0) throw new NotFoundException("No record found!");
        log.LogInformation("Claim report {Form} {Mode} {Routine}: {Rows} row(s) for {User}", f.Form, report.Mode, report.Routine, rows.Count, userCode);
        var mode2 = report.Mode is null ? "" : (report.Mode == "claim" ? "Claim" : "Case") + " - ";
        return new DcuReportResult($"{f.Title} - {mode2}{report.Type}{(string.IsNullOrEmpty(report.Selection) ? "" : " - " + report.Selection)}", columns, rows, truncated);
    }
}
